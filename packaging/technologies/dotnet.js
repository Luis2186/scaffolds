import { spawnSync } from 'node:child_process';
import { mkdtempSync, readdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { remove, UserError } from '../shared.js';

export const label = '.NET';
export const exampleName = 'Acme.Ads';
export const hasSample = true;

// What the skills command copies from a new project: the guides that the AI reads, and the skills.
export const guides = ['AGENTS.md', 'CLAUDE.md', 'GEMINI.md', 'docs/conventions.md'];
export const skillsFolder = '.claude/skills';

// The name that the guides use, from the only solution file of the folder.
export function findName(folder) {
  const solutions = readdirSync(folder).filter((file) => /\.slnx?$/.test(file));
  return solutions.length === 1 ? solutions[0].replace(/\.slnx?$/, '') : undefined;
}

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

export function create({ template, name, sample, folder, output = name }) {
  // A temporary home for the template engine, so that nothing stays installed or collides with other versions.
  const hive = mkdtempSync(join(tmpdir(), 'scaffolds-'));
  try {
    const steps = [
      ['new', 'install', folder, '--debug:custom-hive', hive],
      ['new', template, '-n', name, '-o', output, ...(sample ? ['--sample'] : []), '--debug:custom-hive', hive],
    ];
    for (const step of steps) {
      const { status, signal, error, stdout, stderr } = dotnet(step);
      if (status !== 0) {
        const reason = error?.message ?? (signal ? `Stopped by ${signal}` : `${stdout}${stderr}`.trim());
        throw new UserError(`This failed: dotnet ${step.join(' ')}\n${reason}`);
      }
    }
  } finally {
    remove(hive);
  }
}

function dotnet(args) {
  return spawnSync('dotnet', args, { encoding: 'utf8' });
}
