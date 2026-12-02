import test from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { createInterface } from 'node:readline';

test('a single driver input produces a stream of shared motion snapshots', { timeout: 8000 }, async (t) => {
  const server = spawn(process.execPath, ['prototype/server.mjs'], {
    env: { ...process.env, PORT: '0', BIND: '127.0.0.1', ROOM_CODE: 'b'.repeat(32) },
    stdio: ['ignore', 'pipe', 'inherit'],
  });
  t.after(() => server.kill());
  const output = createInterface({ input: server.stdout });
  const line = await new Promise((resolve, reject) => {
    output.once('line', resolve);
    server.once('exit', () => reject(Error('Server failed to start')));
  });
  const url = line.match(/http:\/\/localhost:\d+\S+/)[0].replace('http://localhost', 'ws://127.0.0.1') + 'socket';
  function openSeat(role, token) {
    const socket = new WebSocket(url);
    t.after(() => socket.close());
    const messages = [];
    socket.addEventListener('message', ({ data }) => messages.push(JSON.parse(data)));
    const opened = new Promise((resolve, reject) => {
      socket.addEventListener('open', resolve, { once: true });
      socket.addEventListener('error', () => reject(Error('Game WebSocket handshake failed')), { once: true });
    });
    const send = (value) => socket.send(JSON.stringify(value));
    const until = async (predicate) => {
      const end = performance.now() + 2300;
      while (performance.now() < end) {
        const result = messages.find(predicate);
        if (result) return result;
        await new Promise((resolve) => setTimeout(resolve, 20));
      }
      assert.fail(`No matching socket message for ${role}`);
    };
    socket.addEventListener('open', () => send({ type:'join', role, token }), { once: true });
    return { opened, send, until, socket, messages };
  }

  const driver = openSeat('driver');
  await driver.opened;
  const joined = await driver.until((m) => m.type === 'joined');
  const passenger = openSeat('passenger');
  await passenger.opened;
  const waiting = await passenger.until((m) => m.state?.ready);
  assert.equal(waiting.state.map.length, 3);
  driver.send({ type:'input', action:'start', inputId:1, throttle:true });
  const moving = await passenger.until((m) => m.state?.position > 0.12);
  const later = await passenger.until((m) => m.state?.position > moving.state.position + 0.2);
  assert.ok(later.state.serverTime > moving.state.serverTime);
  assert.equal(later.state.flash, undefined);
  const driverState = await driver.until((m) => m.state?.inputAck === 1);
  assert.equal(driverState.state.map, undefined);

  const blocked = openSeat('driver');
  await blocked.opened;
  await blocked.until((m) => m.type === 'error');
  driver.socket.close();
  await passenger.until((m) => m.state?.phase === 'driving' && !m.state.ready);
  const resumed = openSeat('driver', joined.token);
  await resumed.opened;
  const round = await resumed.until((m) => m.type === 'joined');
  assert.equal(round.state.phase, 'driving');
  assert.equal(round.state.ready, true);
});
