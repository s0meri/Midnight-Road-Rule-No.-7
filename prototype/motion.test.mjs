import test from 'node:test';
import assert from 'node:assert/strict';
import { advanceMotion, interpolateMotion } from './motion.mjs';

test('local steering and throttle start moving before the server answers', () => {
  const car = { position:0, x:1, speed:0 };
  const predicted = advanceMotion(car, { throttle:true, steer:-1 }, 0.1);
  assert.ok(predicted.speed > 0);
  assert.ok(predicted.position > 0);
  assert.ok(predicted.x < 1);
  assert.equal(car.position, 0);
});

test('passenger uses timestamped positions between irregular arrivals', () => {
  const first = { serverTime:100, position:4, x:-1, speed:10 };
  const last = { serverTime:300, position:6, x:1, speed:10 };
  const middle = interpolateMotion([first,last], 250);
  assert.equal(middle.position, 5.5);
  assert.equal(middle.x, 0.5);
  assert.ok(interpolateMotion([first,last], 2000).position < 8);
});
