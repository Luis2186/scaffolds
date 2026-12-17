#!/usr/bin/env node
// Creates a project with one command: pnpm dlx github:Luis2186/scaffolds <template> <name> [--sample]
// It asks for what is missing. It installs nothing: .NET reads the template from this package.
import { spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { createInterface } from 'node:readline/promises';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

const templatesFolder = fileURLToPath(new URL('../templates', import.meta.url));
const prefix = 'scaffold-';
const whenToChoose = {
  layered: 'it mostly saves and shows data',
  clean: 'the business rules are complex',
  vsa: 'there are many features and they change often',
  modular: 'there are several areas with their own rules',
};

class UserError extends Error {}

function findTemplates() {
  return readdirSync(templatesFolder)
    .map((folder) => join(templatesFolder, folder, '.template.config', 'template.json'))
    .filter((file) => existsSync(file))
    .map((file) => JSON.parse(readFileSync(file, 'utf8')).shortName.slice(prefix.length))
    .sort((a, b) => Object.keys(whenToChoose).indexOf(a) - Object.keys(whenToChoose).indexOf(b));
}

function usage(templates) {
  return [
    'Usage: scaffolds <template> <name> [--sample]',
    '',
    'Templates. Choose it when...',
    ...templates.map((template) => `  ${template.padEnd(8)} ${whenToChoose[template] ?? ''}`),
    '',
    '--sample adds a small Orders example, for studying.',
  ].join('\n');
}

function dotnet(args, options = {}) {
  return spawnSync('dotnet', args, { encoding: 'utf8', ...options });
}

function checkSdk() {
  const { stdout, error } = dotnet(['--list-sdks']);
  const versions = error ? [] : stdout.split('\n').map((line) => Number.parseInt(line, 10));
  if (!versions.some((version) => version >= 10)) {
    throw new UserError('You need the .NET SDK 10 or later: https://dotnet.microsoft.com/download');
  }
}

async function complete(template, name, templates) {
  if (template && name) return [template, name];
  if (!process.stdin.isTTY) throw new UserError(usage(templates));

  const prompt = createInterface({ input: process.stdin, output: process.stdout });
  // Without this, closing the input (Ctrl+D) would end the program as if it had worked.
  const closed = new AbortController();
  prompt.once('close', () => closed.abort());
  const ask = async (question) => (await prompt.question(question, { signal: closed.signal })).trim();
  try {
    if (!template) console.log(`${usage(templates)}\n`);
    return [template ?? (await ask('Template: ')), name ?? (await ask('Project name, for example Acme.Ads: '))];
  } catch (error) {
    throw error.name === 'AbortError' ? new UserError('\nCancelled.') : error;
  } finally {
    prompt.close();
  }
}

// Never hides the result of the creation: antivirus programs can hold a file for a moment.
function remove(folder) {
  try {
    rmSync(folder, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
  } catch (error) {
    console.error(`Could not delete ${folder}: ${error.message}`);
  }
}

function create(template, name, sample) {
  // A temporary home for the template engine, so that nothing stays installed or collides with other versions.
  // Ctrl+C also reaches dotnet. Stay alive to clean up after it.
  process.on('SIGINT', () => {});
  const hive = mkdtempSync(join(tmpdir(), 'scaffolds-'));
  try {
    const steps = [
      ['new', 'install', templatesFolder, '--debug:custom-hive', hive],
      ['new', prefix + template, '-n', name, '-o', name, ...(sample ? ['--sample'] : []), '--debug:custom-hive', hive],
    ];
    for (const step of steps) {
      const { status, signal, error, stdout, stderr } = dotnet(step);
      if (status !== 0) {
        const reason = error?.message ?? (signal ? `Stopped by ${signal}` : `${stdout}${stderr}`.trim());
        throw new UserError(`The project was not created. This failed: dotnet ${step.join(' ')}\n${reason}`);
      }
    }
  } catch (error) {
    remove(name); // It did not exist before, so what is there is half a project.
    throw error;
  } finally {
    remove(hive);
  }
}

async function main() {
  const templates = findTemplates();
  let parsed;
  try {
    parsed = parseArgs({
      allowPositionals: true,
      options: { sample: { type: 'boolean' }, help: { type: 'boolean', short: 'h' } },
    });
  } catch (error) {
    throw new UserError(`${error.message}\n\n${usage(templates)}`);
  }

  const { values, positionals } = parsed;
  if (values.help) return console.log(usage(templates));
  if (positionals.length > 2) throw new UserError(usage(templates));

  const [template, name] = await complete(positionals[0], positionals[1], templates);
  if (!templates.includes(template)) throw new UserError(`There is no template '${template}'.\n\n${usage(templates)}`);
  if (!/^[A-Za-z_]\w*(\.[A-Za-z_]\w*)*$/.test(name)) {
    throw new UserError(`'${name}' is not a valid name. Use letters, numbers and dots, for example Acme.Ads.`);
  }
  if (existsSync(name)) throw new UserError(`The folder '${name}' already exists.`);

  checkSdk();
  console.log(`Creating ${name}...`);
  create(template, name, values.sample);
  console.log(`Done. Continue with ${name}/README.md`);
}

main().catch((error) => {
  console.error(error instanceof UserError ? error.message : error);
  process.exitCode = 1;
});
