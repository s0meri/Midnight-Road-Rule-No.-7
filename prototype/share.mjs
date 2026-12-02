import { spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { fileURLToPath } from 'node:url';

const roomCode = randomBytes(16).toString('hex');
const port = process.env.PORT || '8744';
const origin = `http://127.0.0.1:${port}`;
const game = spawn(process.execPath, [fileURLToPath(new URL('./server.mjs', import.meta.url))], {
  env: { ...process.env, BIND: '127.0.0.1', PORT: port, ROOM_CODE: roomCode },
  stdio: ['ignore', 'pipe', 'inherit'],
});
let tunnel;
let stopping = false;

function stop(code = 0) {
  if (stopping) return;
  stopping = true;
  tunnel?.kill();
  game.kill();
  process.exitCode = code;
}

game.on('error', (err) => { console.error(err.message); stop(1); });
game.on('exit', (code) => stop(code ?? 1));
game.stdout.once('data', () => {
  tunnel = spawn('cloudflared', ['tunnel', '--url', origin, '--no-autoupdate'], {
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  let logs = '';
  let printed = false;
  const showUrl = (chunk) => {
    process.stderr.write(chunk);
    if (printed) return;
    logs = (logs + chunk).slice(-8192);
    const url = logs.match(/https:\/\/[a-z\d-]+\.trycloudflare\.com\b/i)?.[0];
    if (!url) return;
    printed = true;
    console.log(`\n두 사람이 열기  ${url}/${roomCode}/\n`);
  };
  tunnel.stdout.on('data', showUrl);
  tunnel.stderr.on('data', showUrl);
  tunnel.on('error', (err) => { console.error(err.message); stop(1); });
  tunnel.on('exit', (code) => stop(code ?? 1));
});
process.on('SIGINT', () => stop());
process.on('SIGTERM', () => stop());
