import { spawnSync } from 'node:child_process';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { remove, UserError } from '../shared.js';

export const label = '.NET';
export const exampleName = 'Acme.Ads';

export function checkName(name) {
  if (!/^[A-Za-z_]\w*(\.[A-Za-z_]\w*)*$/.test(name)) {
    throw new UserError(`'${name}' is not a valid name. Use letters, numbers and dots, for example ${exampleName}.`);
  }
}

export function checkTools() {
  const { stdout, error } = dotnet(['--list-sdks']);
  const versions = error ? [] : stdout.split('\n').map((line) => Number.parseInt(line, 10));
  if (!versions.some((version) => version >= 10)) {
    throw new UserError('You need the .NET SDK 10 or later: https://dotnet.microsoft.com/download');
  }
}

export function create({ template, name, sample, folder }) {
  // A temporary home for the template engine, so that nothing stays installed or collides with other versions.
  const hive = mkdtempSync(join(tmpdir(), 'scaffolds-'));
  try {
    const steps = [
      ['new', 'install', folder, '--debug:custom-hive', hive],
      ['new', template, '-n', name, '-o', name, ...(sample ? ['--sample'] : []), '--debug:custom-hive', hive],
    ];
    for (const step of steps) {
      const { status, signal, error, stdout, stderr } = dotnet(step);
      if (status !== 0) {
        const reason = error?.message ?? (signal ? `Stopped by ${signal}` : `${stdout}${stderr}`.trim());
        throw new UserError(`The project was not created. This failed: dotnet ${step.join(' ')}\n${reason}`);
      }
    }
  } finally {
    remove(hive);
  }
}

function dotnet(args) {
  return spawnSync('dotnet', args, { encoding: 'utf8' });
}
