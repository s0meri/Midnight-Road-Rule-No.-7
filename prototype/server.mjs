import http from 'node:http';
import { readFile } from 'node:fs/promises';
import { randomUUID } from 'node:crypto';
import { networkInterfaces } from 'node:os';
import { WebSocket, WebSocketServer } from 'ws';
import { makeRound, observe, road, step } from './round.mjs';

const port = Number(process.env.PORT || 8741);
const host = process.env.BIND || '0.0.0.0';
const roomCode = process.env.ROOM_CODE;
if (roomCode && !/^[a-f0-9]{32}$/.test(roomCode)) throw new Error('ROOM_CODE must contain 32 hex characters.');
const roomPrefix = roomCode ? `/${roomCode}` : '';
const seats = { driver: null, passenger: null };
let round = makeRound();
let lastTick = performance.now();
const files = {
  '/': ['index.html', 'text/html; charset=utf-8'],
  '/game.js': ['game.js', 'text/javascript; charset=utf-8'],
  '/motion.mjs': ['motion.mjs', 'text/javascript; charset=utf-8'],
  '/style.css': ['style.css', 'text/css; charset=utf-8'],
};
const online = (role) => Boolean(seats[role] && Date.now() - seats[role].seen < 5000);
const ready = () => online('driver') && online('passenger');
const snapshot = (role) => ({ ...observe(round, role), ready: ready(),
  serverTime: lastTick,
  ...(role === 'driver' ? { inputAck: seats.driver?.inputAck ?? 0 } : {}),
  seats: { driver: online('driver'), passenger: online('passenger') } });

function claimSeat(role, token, socket = null) {
  const existing = seats[role];
  if (online(role) && existing.token !== token) return null;
  const seat = { token: existing && existing.token === token ? token : randomUUID(),
    seen: Date.now(), socket, inputAck: 0 };
  seats[role] = seat;
  if (role === 'driver') round.inputAt = -Infinity;
  existing?.socket?.close(1000, 'Seat moved');
  return seat;
}

function applyIntent(role, seat, body) {
  seat.seen = Date.now();
  if (!ready()) return '';
  if (role === 'driver') {
    if (Number.isSafeInteger(body.inputId)) {
      if (body.inputId < seat.inputAck) return '';
      seat.inputAck = body.inputId;
    }
    if ((body.action === 'start' && round.phase === 'lobby') ||
        (body.action === 'retry' && ['failed', 'escaped'].includes(round.phase))) {
      round = makeRound(round.index + Number(round.phase === 'escaped'));
      round.phase = 'driving';
    }
    if (round.phase === 'driving') {
      if (body.action === 'light') round.headlight = typeof body.headlight === 'boolean' ? body.headlight : !round.headlight;
      round.input = { steer: [-1, 0, 1].includes(body.steer) ? body.steer : 0,
        throttle: body.throttle === true, brake: body.brake === true };
      round.inputAt = performance.now();
    }
  }
  if (role === 'passenger' && body.action === 'confirm' && round.phase === 'driving') {
    if (round.position >= road.gate) return '연결로 진입선이 이미 지나갔습니다.';
    if (!round.signalSeen) return '점멸이 끝난 뒤 경로를 확정하세요.';
    if (body.count !== round.variant.count) return '기록이 맞지 않습니다. 운전자에게 횟수를 다시 확인하세요.';
    round.permit = true;
  }
  return '';
}

setInterval(() => {
  const now = performance.now();
  if (ready()) step(round, Math.min((now - lastTick) / 1000, 0.075), now);
  lastTick = now;
}, 33).unref();

function respond(res, code, body) {
  res.writeHead(code, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' });
  res.end(JSON.stringify(body));
}

async function readJson(req) {
  let data = '';
  for await (const chunk of req) {
    data += chunk;
    if (data.length > 4096) throw new Error('Request too large');
  }
  return JSON.parse(data || '{}');
}

const server = http.createServer(async (req, res) => {
  try {
    const pathname = new URL(req.url, 'http://localhost').pathname;
    if (!pathname.startsWith(`${roomPrefix}/`)) return respond(res, 404, {});
    const path = pathname.slice(roomPrefix.length);
    if (req.method === 'GET' && Object.hasOwn(files, path)) {
      const [file, type] = files[path];
      const body = await readFile(new URL(file, import.meta.url));
      res.writeHead(200, { 'Content-Type': type, 'Cache-Control': 'no-store', 'Referrer-Policy': 'no-referrer' });
      return res.end(body);
    }
    if (req.method !== 'POST' || !['/join', '/play'].includes(path)) return respond(res, 404, {});
    const body = await readJson(req);
    const { role, token } = body ?? {};
    if (!Object.hasOwn(seats, role)) return respond(res, 400, { error: '좌석을 선택하세요.' });

    if (path === '/join') {
      const seat = claimSeat(role, token);
      if (!seat) return respond(res, 409, { error: '이미 사용 중인 좌석입니다.' });
      return respond(res, 200, { token: seat.token, state: snapshot(role) });
    }
    const seat = seats[role];
    if (!seat || seat.token !== token) return respond(res, 403, { error: '좌석 연결이 끝났습니다.' });
    if (body.action === 'leave') {
      seats[role] = null;
      seat.socket?.close();
      return respond(res, 200, {});
    }
    const feedback = applyIntent(role, seat, body);
    return respond(res, 200, { state: snapshot(role), feedback });
  } catch {
    if (!res.headersSent) respond(res, 400, { error: '요청을 읽을 수 없습니다.' });
  }
});

const sockets = new WebSocketServer({ noServer: true, maxPayload: 4096 });
const send = (socket, message) => {
  if (socket.readyState === WebSocket.OPEN && socket.bufferedAmount < 16384) socket.send(JSON.stringify(message));
};

server.on('upgrade', (request, connection, head) => {
  if (request.url !== `${roomPrefix}/socket`) {
    connection.end('HTTP/1.1 404 Not Found\r\nConnection: close\r\n\r\n');
    return;
  }
  sockets.handleUpgrade(request, connection, head, (socket) => sockets.emit('connection', socket));
});

sockets.on('connection', (socket) => {
  let role, seat;
  const joinDeadline = setTimeout(() => socket.terminate(), 5000);
  socket.on('error', () => socket.terminate());
  socket.on('close', () => {
    clearTimeout(joinDeadline);
    if (seat && seats[role] === seat) seat.seen = -Infinity;
  });
  socket.on('message', (data, binary) => {
    if (binary) return socket.close(1003);
    let body;
    try { body = JSON.parse(data); } catch { return socket.close(1007); }
    if (!body || typeof body !== 'object') return socket.close(1007);
    if (!seat) {
      if (body.type !== 'join' || !Object.hasOwn(seats, body.role)) return socket.close(1008);
      role = body.role;
      seat = claimSeat(role, body.token, socket);
      if (!seat) {
        send(socket, { type:'error', error:'이미 사용 중인 좌석입니다.' });
        return socket.close(1008);
      }
      clearTimeout(joinDeadline);
      return send(socket, { type:'joined', token:seat.token, state:snapshot(role) });
    }
    if (seats[role] !== seat) return socket.close(1008);
    if (body.type === 'ping' && Number.isFinite(body.at)) {
      seat.seen = Date.now();
      return send(socket, { type:'pong', at:body.at });
    }
    if (body.type !== 'input') return;
    if (body.action === 'leave') {
      seats[role] = null;
      return socket.close();
    }
    const feedback = applyIntent(role, seat, body);
    if (feedback) send(socket, { type:'feedback', feedback });
  });
});

setInterval(() => {
  for (const [role, seat] of Object.entries(seats)) {
    if (!seat?.socket) continue;
    if (!online(role)) {
      seat.socket.terminate();
      seat.socket = null;
      continue;
    }
    send(seat.socket, { type:'state', state:snapshot(role) });
  }
}, 50).unref();

server.listen(port, host, () => {
  const boundPort = server.address().port;
  console.log(`이 Mac에서 열기  http://localhost:${boundPort}${roomPrefix}/`);
  if (host === '0.0.0.0') {
    const addresses = Object.values(networkInterfaces()).flat().filter((a) => a.family === 'IPv4' && !a.internal);
    for (const a of addresses) console.log(`같은 Wi-Fi의 Mac에서 열기  http://${a.address}:${boundPort}${roomPrefix}/`);
  }
});
