// Installs or updates the skills, the guides and the Claude Code hooks of a template in the project of the current
// folder.
import { spawnSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { remove, UserError } from './shared.js';

const hooksFolder = '.claude/hooks';
const settingsFile = '.claude/settings.json';

export function installSkills(template, givenName) {
  const { technology } = template;
  checkGit();
  const name = givenName ?? technology.findName('.');
  if (!name) {
    throw new UserError(`Add the name that the project uses, for example: --name ${technology.exampleName}`);
  }
  technology.checkName(name);
  technology.checkTools();

  const work = mkdtempSync(join(tmpdir(), 'scaffolds-skills-'));
  let settings;
  try {
    const source = join(work, 'project');
    try {
      technology.create({ template: template.name, name, sample: false, folder: template.folder, output: source });
    } catch (error) {
      throw error instanceof UserError ? new UserError(`Nothing was changed. ${error.message}`) : error;
    }
    const skills = readdirSync(join(source, technology.skillsFolder));
    const hooks = existsSync(join(source, hooksFolder)) ? readdirSync(join(source, hooksFolder)) : [];
    // Only what the template produced, so that nothing is deleted without a copy to put in its place.
    // Each hook is its own file, so that hooks of the team in the same folder stay.
    const paths = [
      ...technology.guides,
      ...skills.map((skill) => `${technology.skillsFolder}/${skill}`),
      ...hooks.map((hook) => `${hooksFolder}/${hook}`),
    ].filter((path) => existsSync(join(source, path)));
    settings = hooks.length > 0 ? mergeSettings(join(source, settingsFile), hooks) : undefined;
    checkCommitted(settings ? [...paths, settingsFile] : paths);
    for (const path of paths) {
      // A skill is replaced as a whole, so that files removed from it go away too.
      remove(path);
      mkdirSync(dirname(path), { recursive: true });
      cpSync(join(source, path), path, { recursive: true });
    }
    if (settings) {
      mkdirSync(dirname(settingsFile), { recursive: true });
      writeFileSync(settingsFile, `${JSON.stringify(settings, null, 2)}\n`);
    }
  } finally {
    remove(work);
  }
  return { skills: technology.skillsFolder, hooks: settings ? hooksFolder : undefined, settings: settings ? settingsFile : undefined };
}

// The settings of the project with the hooks of the template. Its other settings and its own hooks stay. A hook that
// runs one of the template's scripts (.claude/hooks/<script> followed by a quote, a space or the end) is replaced,
// so that running the command again adds nothing twice; the other hooks of its entry stay.
function mergeSettings(templateFile, hooks) {
  const template = JSON.parse(readFileSync(templateFile, 'utf8'));
  let project = {};
  if (existsSync(settingsFile)) {
    try {
      project = JSON.parse(readFileSync(settingsFile, 'utf8'));
    } catch {
      throw new UserError(`${settingsFile} is not valid JSON, so nothing was changed. Fix it and run the command again.`);
    }
  }
  const isObject = (value) => typeof value === 'object' && value !== null && !Array.isArray(value);
  const shapeError = new UserError(`${settingsFile} does not have the shape of Claude Code settings, so nothing was changed.`);
  if (!isObject(project) || (project.hooks !== undefined && !isObject(project.hooks))) throw shapeError;
  const runsTemplateScript = (hook) =>
    hooks.some((script) => {
      const command = String(hook?.command ?? '');
      const at = command.indexOf(`${hooksFolder}/${script}`);
      const next = command.charAt(at + hooksFolder.length + script.length + 1);
      return at >= 0 && (next === '' || next === '"' || next === "'" || /\s/.test(next));
    });
  const merged = { ...project.hooks };
  for (const [event, entries] of Object.entries(template.hooks)) {
    const existing = merged[event] ?? [];
    if (!Array.isArray(existing) || !existing.every(isObject)) throw shapeError;
    const own = existing
      .map((entry) => (Array.isArray(entry.hooks) ? { ...entry, hooks: entry.hooks.filter((hook) => !runsTemplateScript(hook)) } : entry))
      .filter((entry) => !Array.isArray(entry.hooks) || entry.hooks.length > 0);
    merged[event] = [...own, ...entries];
  }
  return { ...project, hooks: merged };
}

function git(args) {
  return spawnSync('git', args, { encoding: 'utf8' });
}

// Git is what lets the person review and undo the update.
function checkGit() {
  const { status, error } = git(['rev-parse', '--is-inside-work-tree']);
  if (error || status !== 0) {
    throw new UserError('Run it in the folder of a project that uses Git, so that you can review what changes.');
  }
}

// Only the files that will be replaced. Without any of them there is nothing to lose, and asking Git
// with no paths would report the whole project.
function checkCommitted(paths) {
  const existing = paths.filter((path) => existsSync(path));
  if (existing.length === 0) return;
  // --ignored, because Git cannot restore what it ignores.
  const { status, error, stdout, stderr } = git(['status', '--porcelain', '--ignored', '--', ...existing]);
  if (error || status !== 0) {
    const reason = (error?.message ?? stderr).trim();
    throw new UserError(['Could not check the files with Git, so nothing was changed.', reason].filter(Boolean).join('\n'));
  }
  const lines = stdout.trimEnd().split('\n').filter(Boolean);
  const ignored = lines.filter((line) => line.startsWith('!!'));
  if (ignored.length > 0) {
    throw new UserError(`Git ignores these files, so the update could not undo their deletion. Delete them, or stop ignoring them:\n${ignored.join('\n')}`);
  }
  if (lines.length > 0) {
    throw new UserError(`These files have changes that are not committed. Commit them first:\n${lines.join('\n')}`);
  }
}
