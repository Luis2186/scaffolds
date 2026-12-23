#!/usr/bin/env node
// Creates a project with one command: pnpm dlx github:Luis2186/scaffolds <template> <name> [--web <React template>] [--sample]
// It asks for what is missing, and leaves nothing installed. It also lists the templates, and brings
// the skills and the guides of a template to an existing project.
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { createInterface } from 'node:readline/promises';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';
import { checkNames, createFullstack } from './fullstack.js';
import { remove, UserError } from './shared.js';
import { installSkills } from './skills.js';
import * as dotnet from './technologies/dotnet.js';
import * as react from './technologies/react.js';

// The key is the folder in templates/ and the start of the template names. A technology exports:
// label, exampleName, hasSample, checkName(name), checkTools(), create({ template, name, sample, folder, output }),
// and for the skills command: guides, skillsFolder and findName(folder). See technologies/dotnet.js.
const technologies = { dotnet, react };
const templatesFolder = fileURLToPath(new URL('../templates', import.meta.url));
// What a project with a backend and a frontend has besides its two templates.
const overlay = join(templatesFolder, 'fullstack');

// A template is any folder with a scaffold.json: templates/dotnet/clean is dotnet-clean.
function findTemplates() {
  return Object.entries(technologies).flatMap(([key, technology]) => {
    const folder = join(templatesFolder, key);
    return readdirSync(folder)
      .filter((name) => existsSync(join(folder, name, 'scaffold.json')))
      .map((name) => ({
        name: `${key}-${name}`,
        technology,
        folder,
        ...JSON.parse(readFileSync(join(folder, name, 'scaffold.json'), 'utf8')),
      }))
      .sort((a, b) => a.order - b.order);
  });
}

function list(templates) {
  const width = Math.max(...templates.map(({ name }) => name.length)) + 2;
  return Object.values(technologies)
    .map((technology) =>
      [
        technology.label,
        ...templates
          .filter((template) => template.technology === technology)
          .map(({ name, useWhen }) => `  ${name.padEnd(width)}${useWhen}`),
      ].join('\n'),
    )
    .join('\n\n');
}

function usage(templates) {
  return [
    'Usage: scaffolds <template> <name> [--web <React template>] [--sample]',
    '       scaffolds list',
    '       scaffolds skills <template> [--name <name>]',
    '',
    list(templates),
    '',
    `--web adds a frontend to a .NET template, in one project: ${joinable(templates).join(', ')}.`,
    '--sample adds a small example, for studying. Only the .NET templates have one.',
    'skills installs or updates the skills and the guides of a template in the project of this folder.',
  ].join('\n');
}

// The React templates that can be the frontend of a .NET project: static files, which the API can serve.
function joinable(templates) {
  return templates.filter(({ joinsBackend }) => joinsBackend).map(({ name }) => name);
}

// --web needs a .NET template, and a React template that a .NET application can serve.
function findWeb(name, template, templates) {
  if (template.technology !== dotnet) throw new UserError(`--web adds a frontend to a .NET template, and '${template.name}' is not one.`);
  const web = findTemplate(name, templates);
  if (!web.joinsBackend) throw new UserError(`'${name}' cannot be the frontend of a .NET project. Use ${joinable(templates).join(' or ')}.`);
  return web;
}

// Asks one question after another. Closing the input (Ctrl+D) is an error, not a silent end.
async function withPrompt(questions) {
  const prompt = createInterface({ input: process.stdin, output: process.stdout });
  const closed = new AbortController();
  prompt.once('close', () => closed.abort());
  try {
    return await questions(async (question) => (await prompt.question(question, { signal: closed.signal })).trim());
  } catch (error) {
    throw error.name === 'AbortError' ? new UserError('\nCancelled.') : error;
  } finally {
    prompt.close();
  }
}

function findTemplate(name, templates) {
  const template = templates.find((candidate) => candidate.name === name);
  if (!template) throw new UserError(`There is no template '${name}'.\n\n${usage(templates)}`);
  return template;
}

async function choose([templateName, projectName], templates) {
  if (templateName && projectName) return [findTemplate(templateName, templates), projectName];
  if (templateName) findTemplate(templateName, templates);
  if (!process.stdin.isTTY) throw new UserError(usage(templates));

  return withPrompt(async (ask) => {
    if (!templateName) console.log(`${list(templates)}\n`);
    const template = findTemplate(templateName ?? (await ask('Template: ')), templates);
    return [template, await ask(`Project name, for example ${template.technology.exampleName}: `)];
  });
}

function create(template, web, name, sample) {
  // Ctrl+C also reaches the programs that this one starts. Stay alive to clean up after them.
  process.on('SIGINT', () => {});
  try {
    if (web) createFullstack({ backend: template, web, name, sample, overlay });
    else template.technology.create({ template: template.name, name, sample, folder: template.folder });
  } catch (error) {
    remove(name); // It did not exist before, so what is there is half a project.
    throw error instanceof UserError ? new UserError(`The project was not created. ${error.message}`) : error;
  }
}

async function main() {
  const templates = findTemplates();
  let parsed;
  try {
    parsed = parseArgs({
      allowPositionals: true,
      options: { sample: { type: 'boolean' }, web: { type: 'string' }, name: { type: 'string' }, help: { type: 'boolean', short: 'h' } },
    });
  } catch (error) {
    throw new UserError(`${error.message}\n\n${usage(templates)}`);
  }

  const { values, positionals } = parsed;
  if (values.help) return console.log(usage(templates));
  if (positionals[0] === 'list') {
    if (positionals.length > 1 || values.sample || values.web || values.name) {
      throw new UserError("Write 'scaffolds list' without anything else.");
    }
    return console.log(list(templates));
  }
  if (positionals[0] === 'skills') {
    if (positionals.length !== 2 || values.sample || values.web) {
      throw new UserError(`Write 'scaffolds skills <template>', for example 'scaffolds skills ${templates[0].name}'.`);
    }
    const template = findTemplate(positionals[1], templates);
    const installed = installSkills(template, values.name);
    const hooks = installed.hooks ? `, the hooks in ${installed.hooks} and ${installed.settings}` : '';
    return console.log(`Done. The skills are in ${installed.skills}${hooks}. Review the changes with 'git status' and 'git diff'.`);
  }
  if (values.name) throw new UserError(`--name is only for 'scaffolds skills'.\n\n${usage(templates)}`);
  if (positionals.length > 2) throw new UserError(usage(templates));

  const [template, name] = await choose(positionals, templates);
  const web = values.web === undefined ? undefined : findWeb(values.web, template, templates);
  if (values.sample && !template.technology.hasSample) {
    throw new UserError(`'${template.name}' has no example, so --sample does not apply.`);
  }
  template.technology.checkName(name);
  if (web) checkNames(name, web);
  if (existsSync(name)) throw new UserError(`The folder '${name}' already exists.`);
  template.technology.checkTools();

  console.log(`Creating ${name}...`);
  create(template, web, name, values.sample);
  console.log(`Done. Continue with ${name}/README.md`);
}

main().catch((error) => {
  console.error(error instanceof UserError ? error.message : error);
  process.exitCode = 1;
});
