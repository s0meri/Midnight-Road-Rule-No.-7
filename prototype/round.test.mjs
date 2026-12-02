import test from 'node:test';
import assert from 'node:assert/strict';
import { makeRound, observe, road, step } from './round.mjs';

function drive(index, configure) {
  const round = makeRound(index);
  round.phase = 'driving';
  const pulses = new Set();
  for (let i = 0; i < 6000 && round.phase === 'driving'; i++) {
    round.input = { steer: 0, throttle: true, brake: false };
    round.inputAt = i * 50;
    configure(round);
    step(round, .05, round.inputAt);
    if (observe(round, 'driver').flash) pulses.add(Math.floor((round.time - round.signalStart) / 1.5));
  }
  return { round, pulses };
}

test('both flash patterns lead to the corresponding lane in about three minutes', () => {
  for (const [index, side, count] of [[0, 1.6, 2], [1, -1.6, 3]]) {
    const { round, pulses } = drive(index, (state) => {
      if (state.signalSeen) state.permit = true;
      if (state.position > road.gate - 20) {
        state.headlight = false;
        state.x = side;
      }
    });
    assert.equal(round.phase, 'escaped');
    assert.equal(pulses.size, count);
    assert.ok(round.time >= 180 && round.time <= 300);
    assert.equal(observe(round, 'driver').map, undefined);
    assert.equal(observe(round, 'passenger').flash, undefined);
  }
});

test('the tunnel reports the first unmet condition', () => {
  for (const [expected, permit, headlight, x] of [
    [/확정하기 전에/, false, false, 1.6],
    [/전조등/, true, true, 1.6],
    [/차선/, true, false, -1.6],
  ]) {
    const { round } = drive(0, (state) => Object.assign(state, { permit, headlight, x }));
    assert.equal(round.phase, 'failed');
    assert.match(round.fault, expected);
  }
});

test('a retry starts with a clean car and the same clue pattern', () => {
  const { round } = drive(0, () => {});
  const retry = makeRound(round.index);
  assert.equal(retry.position, 0);
  assert.equal(retry.phase, 'lobby');
  assert.equal(retry.headlight, true);
  assert.equal(retry.permit, false);
  assert.deepEqual(retry.variant, round.variant);
});
