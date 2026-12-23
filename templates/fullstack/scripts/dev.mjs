// Starts everything for development: the database, the API and the frontend. Ctrl+C stops the API and the frontend.
// The database keeps running: docker compose stop.
import { spawn, spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('..', import.meta.url));
// On Windows pnpm is a script, which needs a shell. The commands are fixed text, so there is nothing to escape.
const options = (folder) => ({ cwd: `${root}${folder}`, stdio: 'inherit', shell: true });

for (const [folder, command] of [
  ['', 'docker compose up -d --wait'],
  ['frontend', 'pnpm install --frozen-lockfile'],
]) {
  const { status } = spawnSync(command, options(folder));
  if (status !== 0) process.exit(status ?? 1);
}

const running = [
  spawn('dotnet run --project src/App.Template.Api', options('backend')),
  spawn('pnpm dev', options('frontend')),
];

// Ctrl+C reaches the API and the frontend too: wait for them. If one stops, stop the other.
process.on('SIGINT', () => {});
let stopping = false;
for (const child of running) {
  child.on('exit', (code) => {
    process.exitCode ||= code ?? 0;
    if (stopping) return;
    stopping = true;
    for (const other of running.filter(({ exitCode, signalCode }) => exitCode === null && signalCode === null)) stop(other);
  });
}

// On Windows, ending the shell leaves alive what it started.
function stop(child) {
  if (process.platform === 'win32') spawnSync('taskkill', ['/pid', String(child.pid), '/t', '/f']);
  else child.kill('SIGTERM');
}
