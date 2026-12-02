import { advanceMotion, interpolateMotion } from './motion.mjs';

const $ = (id) => document.getElementById(id);
const canvas = $('road');
const ctx = canvas.getContext('2d');
const W = canvas.width, H = canvas.height;
const keyboard = new Set();
let role = '', state = null, displayed = 0, lateral = 1.6;
let socket, requestedSeat = '', reconnectTimer, lastReceived = 0, lastStateAt = 0, error = '';
let cruise = false;
let audio, engine, volume, lastKnock = -1;
let lastMap = '';
let inputId = 0, pendingLight = null, rtt = null;
let pose = { position:0, x:1.6, speed:0 }, frameAt = performance.now();
let samples = [], clockOffset = null;

function send(message) {
  if (socket?.readyState !== WebSocket.OPEN) return false;
  socket.send(JSON.stringify(message));
  return true;
}

function join(seat, resume = false) {
  if (socket) return;
  requestedSeat = seat;
  const url = new URL('./socket', location.href);
  url.protocol = url.protocol === 'https:' ? 'wss:' : 'ws:';
  const connection = new WebSocket(url);
  socket = connection;
  let denied = '';
  const joinDeadline = setTimeout(() => connection.close(), 4500);

  connection.addEventListener('open', () => {
    const saved = JSON.parse(sessionStorage.getItem('seat') || 'null');
    if (socket === connection) send({ type:'join', role:seat, token:saved?.role === seat ? saved.token : '' });
  });
  connection.addEventListener('message', ({ data }) => {
    if (socket !== connection) return;
    const message = JSON.parse(data);
    const now = performance.now();
    lastReceived = now;
    if (message.type === 'joined') {
      clearTimeout(joinDeadline);
      role = seat;
      sessionStorage.setItem('seat', JSON.stringify({ role, token:message.token }));
      inputId = 0;
      pendingLight = null;
      rtt = null;
      acceptState(message.state, now, true);
      send({ type:'ping', at:now });
    } else if (message.type === 'state') acceptState(message.state, now);
    else if (message.type === 'feedback') $('map-feedback').textContent = message.feedback;
    else if (message.type === 'pong') {
      rtt = Math.max(0, now - message.at);
      $('ping').textContent = `왕복 ${Math.round(rtt)} ms`;
    } else if (message.type === 'error') denied = message.error;
  });
  connection.addEventListener('close', () => {
    clearTimeout(joinDeadline);
    if (socket !== connection) return;
    socket = null;
    pendingLight = null;
    $('ping').textContent = '';
    releaseInput();
    if (denied) {
      resetSeat();
      $('lobby-error').textContent = denied;
    } else if (role === seat || resume) {
      error = '다시 연결하는 중';
      update();
      reconnectTimer = setTimeout(() => {
        if (requestedSeat === seat) join(seat, true);
      }, 850);
    } else {
      $('lobby-error').textContent = '실시간 연결을 열 수 없습니다. 새 게임 링크를 확인하세요.';
    }
  });
}

function controls() {
  return {
    throttle:cruise || keyboard.has('KeyW') || keyboard.has('ArrowUp'),
    brake:keyboard.has('KeyS') || keyboard.has('ArrowDown'),
    steer:Number(keyboard.has('KeyD') || keyboard.has('ArrowRight')) -
      Number(keyboard.has('KeyA') || keyboard.has('ArrowLeft')),
  };
}

function sendControls(action, headlight) {
  return send({ type:'input', inputId, ...controls(), action, headlight });
}

function action(value, count) {
  if (!role || !state?.ready) return;
  if (role === 'passenger') return send({ type:'input', action:value, count });
  ++inputId;
  if (value === 'light' && state.phase === 'driving') {
    const on = !(pendingLight?.on ?? state.headlight);
    if (sendControls(value, on)) pendingLight = { id:inputId, on };
    update();
  } else if (value !== 'light') sendControls(value);
}

function acceptState(next, now, reconnect = false) {
  lastStateAt = now;
  const reset = reconnect || !state || state.index !== next.index ||
    (state.phase !== 'driving' && next.phase === 'driving');
  if (reset) {
    pose = next;
    displayed = next.position;
    lateral = next.x;
    samples = [];
    clockOffset = null;
    lastKnock = -1;
    $('map-feedback').textContent = '';
  }
  if (state?.ready && !next.ready) {
    releaseInput();
    samples = [];
  }
  state = next;
  error = '';
  if (!next.ready || (pendingLight && next.inputAck >= pendingLight.id)) pendingLight = null;
  if (role === 'passenger') {
    const observedOffset = now - next.serverTime;
    clockOffset = clockOffset === null ? observedOffset : Math.min(observedOffset, clockOffset + 0.8);
    if (samples.at(-1)?.serverTime === next.serverTime) samples[samples.length - 1] = next;
    else samples.push(next);
    if (samples.length > 32) samples.shift();
    if (next.permit && $('map-feedback').textContent !== '경로 확정. 운전자에게 차선을 알려주세요.') {
      $('map-feedback').textContent = '경로 확정. 운전자에게 차선을 알려주세요.';
    }
  }
  update();
}

setInterval(() => {
  if (role === 'driver' && socket?.readyState === WebSocket.OPEN && state?.ready) sendControls();
}, 120);
setInterval(() => {
  if (!role || socket?.readyState !== WebSocket.OPEN) return;
  const now = performance.now();
  if (now - lastReceived > 4500) socket.close();
  else send({ type:'ping', at:now });
}, 1000);

function update() {
  $('lobby').hidden = Boolean(role);
  $('controls').hidden = !role;
  $('driver-controls').hidden = role !== 'driver';
  $('passenger-controls').hidden = role !== 'passenger';
  $('seat-name').textContent = role === 'driver' ? '운전석' : role === 'passenger' ? '조수석' : '야간 통행 안내';
  if (!role || !state) return;
  const { phase, ready, position, speed, headlight, fault, signalSeen, flash, time } = state;
  const speedLabel = `${Math.round(speed * 3.6)} km/h · 전조등 ${(pendingLight?.on ?? headlight) ? '켜짐' : '꺼짐'}${cruise ? ' · 정속 주행' : ''}`;
  if ($('speed').textContent !== speedLabel) $('speed').textContent = speedLabel;
  const ended = phase === 'escaped' || phase === 'failed';
  $('result').hidden = !ended;
  $('retry').hidden = !ended || role !== 'driver';
  $('retry').disabled = !ready;
  $('retry').textContent = phase === 'escaped' ? '다른 조합으로 출발' : '같은 조합으로 재시도';
  if (ended) {
    $('result-title').textContent = phase === 'escaped' ? '연결로 통과' : '도로가 다시 끊겼습니다';
    $('result-detail').textContent = phase === 'escaped'
      ? `소요 시간 ${Math.floor(time / 60)}분 ${Math.floor(time % 60)}초. 출구 기록에 같은 차량 번호가 이미 적혀 있었습니다.`
      : fault;
  }
  $('start').hidden = phase !== 'lobby';
  $('start').disabled = !ready;
  $('start').textContent = ready ? '출발' : '조수석 연결 대기';
  if (role === 'passenger' && state.map) {
    const spec = state.map.join(',');
    if (lastMap !== spec) {
      $('map').replaceChildren(...state.map.map((side, index) => {
        const button = document.createElement('button');
        button.textContent = `${index + 1}회 · ${side === 'LEFT' ? '왼쪽' : '오른쪽'}`;
        button.onclick = () => action('confirm', index + 1);
        return button;
      }));
      lastMap = spec;
    }
    for (const button of $('map').children) button.disabled = !ready || phase !== 'driving' || state.permit;
  }
  let note = '';
  if (error) note = `연결 확인 중 · ${error}`;
  else if (!ready) note = '상대의 접속을 기다리는 중';
  else if (phase === 'lobby') note = '두 사람 모두 탑승했습니다.';
  else if (phase === 'driving') {
    if (position < 360) note = '안내 방송 · 서원순환도로에 진입했습니다.';
    else if (position < 520) note = '안내 방송 · 지난번과 같은 두 분이군요.';
    else if (position < 830) note = role === 'driver' ? '폐터널 앞에서 비상등 점멸 횟수를 세세요.' : '운전자에게 점멸 횟수를 듣고 지도에서 차선을 찾으세요.';
    else if (position < 1130) note = role === 'driver'
      ? flash ? '◆ 비상등' : signalSeen ? '점멸 종료 · 횟수를 조수석에 전하세요.' : '비상등 신호를 세세요.'
      : '지도와 신호를 대조하세요.';
    else if (position < 1320) note = '뒷좌석 · “그냥 불 켜고 가. 여기 처음이잖아.”';
    else if (position < 1470) note = '주황 표식 전에 소등 · 지도 차선 유지 · 정차 금지';
    else if (position < 1630) note = '유도등이 끝날 때까지 그대로.';
    else note = '소등 구간 끝 · 전조등을 켜도 됩니다.';
  }
  if ($('note').textContent !== note) $('note').textContent = note;
  if (volume && audio) {
    engine.frequency.setTargetAtTime(35 + speed * 3, audio.currentTime, 0.08);
    volume.gain.setTargetAtTime(phase === 'driving' && ready && !error ? 0.023 : 0, audio.currentTime, .1);
    const knock = position >= 1470 ? Math.floor((position - 1470) / 32) : -1;
    if (knock >= 0 && knock < 4 && knock !== lastKnock) {
      lastKnock = knock;
      const hit = audio.createOscillator(), gain = audio.createGain();
      hit.frequency.setValueAtTime(125, audio.currentTime);
      hit.frequency.exponentialRampToValueAtTime(40, audio.currentTime + .17);
      gain.gain.setValueAtTime(.095, audio.currentTime);
      gain.gain.exponentialRampToValueAtTime(.001, audio.currentTime + .18);
      hit.connect(gain).connect(audio.destination);
      hit.start(); hit.stop(audio.currentTime + .2);
    }
  }
}

function polygon(color, points) {
  ctx.fillStyle = color;
  ctx.beginPath();
  points.forEach(([x,y], index) => index ? ctx.lineTo(x,y) : ctx.moveTo(x,y));
  ctx.closePath();
  ctx.fill();
}

function paint(now = performance.now()) {
  requestAnimationFrame(paint);
  const dt = Math.min((now - frameAt) / 1000, 0.05);
  frameAt = now;
  const age = Math.max(0, now - lastStateAt);
  if (state?.phase === 'driving' && state.ready && !error && age < 1500) {
    if (role === 'driver') {
      const input = controls();
      pose = advanceMotion(pose, input, dt);
      if (state.inputAck >= inputId && age < 220) {
        const lead = Math.min(0.25, (age + (rtt ?? 0) / 2) / 1000);
        const target = advanceMotion(state, input, lead);
        const blend = 1 - Math.exp(-dt * 7);
        pose.position += (target.position - pose.position) * blend;
        pose.x += (target.x - pose.x) * blend;
        pose.speed += (target.speed - pose.speed) * blend;
      }
    } else if (samples.length) {
      pose = interpolateMotion(samples, now - clockOffset - 115);
    }
    displayed = Math.max(displayed, pose.position);
    lateral = pose.x;
  }
  const tunnel = displayed >= 830 && displayed < 1780;
  const lit = pendingLight?.on ?? state?.headlight ?? true;
  const eye = lateral + (role === 'passenger' ? .65 : -.38);
  const horizon = 226;
  const depth = 710;
  const project = (x,y,z) => {
    const k = depth / Math.max(z,.2);
    return [W / 2 + (x - eye) * k, horizon + (1.55 - y) * k];
  };
  const sky = ctx.createLinearGradient(0,0,0,H);
  sky.addColorStop(0, tunnel ? '#080a09' : '#111c22');
  sky.addColorStop(.52, tunnel ? '#262620' : '#374346');
  sky.addColorStop(1, '#0c1210');
  ctx.fillStyle = sky; ctx.fillRect(0,0,W,H);
  if (!tunnel) {
    polygon('#172427', [[0,238],[0,148],[109,108],[221,160],[312,132],[457,196],[560,209],[705,161],[828,109],[934,144],[1120,85],[W,270]]);
    polygon('#101c1e', [[0,279],[0,179],[135,151],[260,206],[380,180],[535,233],[675,204],[790,186],[990,166],[1120,188],[W,306]]);
  }
  for (let i = 35; i >= 0; i--) {
    const marker = Math.floor(displayed / 8) * 8 + i * 8;
    const near = Math.max(3, marker - displayed);
    const far = marker + 8 - displayed;
    if (far <= near) continue;
    const stripe = Math.round(marker / 8) % 2 === 0;
    const inTunnel = marker >= 830 && marker < 1780;
    const floor = lit ? (stripe ? '#454741' : '#41433e') : (stripe ? '#1e2521' : '#191f1c');
    const quad = (left,right,color) => polygon(color, [project(left,0,far),project(right,0,far),project(right,0,near),project(left,0,near)]);
    quad(-24,24,inTunnel ? '#24251f' : '#192321');
    quad(-3.55,3.55,floor);
    for (const edge of [-3.38,3.38]) quad(edge-.045,edge+.045,lit ? '#a3a495' : '#405d51');
    if (stripe) quad(-.04,.04,lit ? '#c3bc9e' : '#4e6356');
    if (inTunnel) {
      for (const wall of [-4.15,4.15]) {
        polygon(lit ? (stripe ? '#36352e' : '#31312a') : '#111612',
          [project(wall,0,far),project(wall,5.2,far),project(wall,5.2,near),project(wall,0,near)]);
        const [lx,ly] = project(wall * .87,.16,near);
        const k = Math.min(18,450 / near);
        ctx.fillStyle = '#7fb3a0'; ctx.fillRect(lx-k*.6,ly,k*1.2,k*.28+1);
      }
      polygon(stripe ? '#292a23' : '#242620',
        [project(-4.15,5.2,far),project(4.15,5.2,far),project(4.15,5.2,near),project(-4.15,5.2,near)]);
    }
    if (stripe && !inTunnel && i > 0) {
      for (const sign of [-1,1]) {
        const x = sign * (5.5 + (i % 5) * .64);
        const y = 1.8 + (i % 4) * .32;
        polygon('#101917',[project(x-.75,0,near),project(x,y,near),project(x+.75,0,near)]);
      }
    }
  }
  for (const [mark,color] of [[830,'#535851'],[1470,'#f4a55a'],[1630,'#9bc9b1']]) {
    const z = mark - displayed;
    if (z < 4 || z > 245) continue;
    polygon(color,[project(-4,0,z+1),project(4,0,z+1),project(4,0,z),project(-4,0,z)]);
    for (const x of [-4,4]) {
      polygon(color,[project(x-.08,0,z),project(x+.08,0,z),project(x+.08,4.3,z),project(x-.08,4.3,z)]);
    }
    if (mark === 830) polygon(color,[project(-4,4.3,z),project(4,4.3,z),project(4,4.6,z),project(-4,4.6,z)]);
  }
  if (role === 'driver' && state?.flash) {
    const glow = ctx.createRadialGradient(W*.5,horizon-54,1,W*.5,horizon-54,85);
    glow.addColorStop(0,'#ffd589'); glow.addColorStop(.14,'#fda04fcc'); glow.addColorStop(1,'#f0952300');
    ctx.fillStyle = glow; ctx.fillRect(W*.5-85,horizon-139,170,170);
  }
  const center = role === 'passenger' ? 235 : 455;
  const vignette = ctx.createRadialGradient(W/2,H*.42,90,W/2,H*.5,W*.64);
  vignette.addColorStop(0,'#0000'); vignette.addColorStop(1,'#000e');
  ctx.fillStyle=vignette; ctx.fillRect(0,0,W,H);
  polygon('#101412',[[0,H],[0,525],[182,509],[360,499],[682,502],[879,511],[W,533],[W,H]]);
  polygon('#242924',[[0,534],[184,517],[362,507],[681,510],[881,519],[W,541],[881,526],[681,517],[362,514],[182,524],[0,541]]);
  polygon('#151b18',[[0,0],[58,0],[130,496],[0,540]]);
  polygon('#151b18',[[W,0],[W-58,0],[W-116,518],[W,543]]);
  ctx.lineWidth = 13; ctx.strokeStyle = '#2a302a';
  ctx.beginPath(); ctx.arc(center,567,61,0,Math.PI*2);ctx.stroke();
  ctx.fillStyle='#1d2420';ctx.fillRect(W/2-67,534,134,34);
  ctx.fillStyle=lit?'#cfb27a':'#628174';ctx.font='16px monospace';ctx.textAlign='center';
  ctx.fillText(state ? `${Math.floor(state.time / 60).toString().padStart(2,'0')}:${Math.floor(state.time % 60).toString().padStart(2,'0')}` : '03:07',W/2,557);
}

$('driver').onclick = () => join('driver');
$('passenger').onclick = () => join('passenger');
$('start').onclick = () => action('start');
$('retry').onclick = () => action('retry');
function resetSeat() {
  requestedSeat = '';
  clearTimeout(reconnectTimer);
  const previous = socket;
  socket = null;
  previous?.close();
  role = ''; state = null; pendingLight = null; cruise = false; keyboard.clear();
  displayed = 0; lateral = 1.6; error = '';
  sessionStorage.removeItem('seat');
  $('note').textContent = ''; $('speed').textContent = ''; $('result').hidden = true;
  $('map-feedback').textContent = ''; $('ping').textContent = ''; $('lobby-error').textContent = '';
  if (volume && audio) volume.gain.setTargetAtTime(0,audio.currentTime,.1);
  update();
}
$('leave').onclick = () => {
  send({ type:'input', action:'leave' });
  resetSeat();
};
$('audio').onclick = async () => {
  if (!audio) {
    audio = new AudioContext();
    engine = audio.createOscillator(); volume = audio.createGain();
    engine.type = 'triangle'; volume.gain.value = 0;
    engine.connect(volume).connect(audio.destination); engine.start();
  }
  const on = $('audio').getAttribute('aria-pressed') !== 'true';
  await (on ? audio.resume() : audio.suspend());
  $('audio').setAttribute('aria-pressed', String(on));
  $('audio').textContent = on ? '소리 끄기' : '소리 켜기';
};
window.addEventListener('keydown', (event) => {
  if (role !== 'driver' || !['KeyW','KeyA','KeyS','KeyD','KeyF','KeyC','ArrowUp','ArrowDown','ArrowLeft','ArrowRight'].includes(event.code)) return;
  event.preventDefault();
  if (event.repeat) return;
  if (event.code === 'KeyS' || event.code === 'ArrowDown') cruise = false;
  if (event.code === 'KeyF') return action('light');
  if (event.code === 'KeyC') {
    if (state?.phase !== 'driving' || !state.ready) return;
    cruise = !cruise;
  } else keyboard.add(event.code);
  ++inputId;
  sendControls();
});
window.addEventListener('keyup', (event) => {
  if (!keyboard.delete(event.code)) return;
  ++inputId;
  sendControls();
});
function releaseInput() {
  const hadInput = keyboard.size > 0 || cruise;
  keyboard.clear();
  cruise = false;
  if (hadInput && role === 'driver') {
    ++inputId;
    sendControls();
  }
}
window.addEventListener('blur', releaseInput);
document.addEventListener('visibilitychange', () => { if (document.hidden) releaseInput(); });
const savedSeat = JSON.parse(sessionStorage.getItem('seat') || 'null');
if (savedSeat?.role) join(savedSeat.role, true);
paint();
