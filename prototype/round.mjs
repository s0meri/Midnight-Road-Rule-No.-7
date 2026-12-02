import { advanceMotion } from './motion.mjs';

export const road = Object.freeze({ tunnel: 830, signal: 940, gate: 1470, clear: 1630, finish: 1930 });
const variants = [
  { count: 2, map: ['LEFT', 'RIGHT', 'LEFT'] },
  { count: 3, map: ['RIGHT', 'RIGHT', 'LEFT'] },
];

export function makeRound(index = 0) {
  const variant = variants[index % variants.length];
  return {
    index, variant, phase: 'lobby', position: 0, x: 1.6, speed: 0, headlight: true,
    signalStart: null, time: 0, input: { steer: 0, throttle: false, brake: false },
    permit: false, fault: '', signalSeen: false, inputAt: 0,
  };
}

export function step(round, dt, now) {
  if (round.phase !== 'driving') return;
  const input = now - round.inputAt < 1700 ? round.input : { steer: 0, throttle: false, brake: true };
  const previous = round.position;
  round.time += dt;
  Object.assign(round, advanceMotion(round, input, dt));
  if (round.signalStart === null && round.position >= road.signal) round.signalStart = round.time;
  const endOfSignal = round.signalStart !== null && round.time - round.signalStart >= round.variant.count * 1.5;
  round.signalSeen ||= endOfSignal;

  if (round.position >= road.gate && previous < road.clear && !round.fault) {
    const correctSide = round.variant.map[round.variant.count - 1] === 'LEFT' ? round.x < -0.5 : round.x > 0.5;
    if (!round.permit) round.fault = '조수석에서 지도 경로를 확정하기 전에 연결로에 진입했습니다.';
    else if (round.headlight) round.fault = '연결로에서 전조등 불빛이 감지됐습니다.';
    else if (!correctSide) round.fault = '지도에 적힌 차선을 벗어났습니다.';
    else if (round.speed < 0.8) round.fault = '소등 구간에서 차가 멈췄습니다.';
  }
  if (round.position >= road.clear && round.fault) round.phase = 'failed';
  if (round.position >= road.finish && !round.fault) round.phase = 'escaped';
}

export function observe(round, role) {
  const elapsed = round.signalStart === null ? -1 : round.time - round.signalStart;
  const flash = elapsed >= 0 && elapsed < round.variant.count * 1.5 && elapsed % 1.5 < 0.55;
  return {
    phase: round.phase, index: round.index, position: round.position, x: round.x, speed: round.speed,
    time: round.time, headlight: round.headlight, permit: round.permit, fault: round.fault,
    ...(role === 'driver' ? { flash, signalSeen: round.signalSeen } : { map: round.variant.map }),
  };
}
