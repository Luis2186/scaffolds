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

// Outside Windows each one leads its own group, so that stopping it also stops what it started. It has no input,
// because a group in the background stops when it reads the terminal.
const windows = process.platform === 'win32';
const start = (command, folder) => spawn(command, { ...options(folder), stdio: ['ignore', 'inherit', 'inherit'], detached: !windows });
const running = [start('dotnet run --project src/App.Template.Api', 'backend'), start('pnpm dev', 'frontend')];

// When one ends, or the person presses Ctrl+C or closes the terminal, both stop.
let stopping = false;
function stopAll() {
  if (stopping) return;
  stopping = true;
  for (const { pid } of running) {
    if (windows) spawnSync('taskkill', ['/pid', String(pid), '/t', '/f']);
    else {
      try {
        process.kill(-pid, 'SIGTERM');
      } catch {
        // It had already ended.
      }
    }
  }
}
for (const signal of ['SIGINT', 'SIGTERM', 'SIGHUP']) process.on(signal, stopAll);
for (const child of running) {
  child.on('exit', (code) => {
    if (!stopping) process.exitCode = code ?? 1;
    stopAll();
  });
}
