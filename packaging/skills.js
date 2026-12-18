// Installs or updates the skills and the guides of a template in the project of the current folder.
import { spawnSync } from 'node:child_process';
import { cpSync, existsSync, mkdtempSync, readdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { remove, UserError } from './shared.js';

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
  try {
    const source = join(work, 'project');
    try {
      technology.create({ template: template.name, name, sample: false, folder: template.folder, output: source });
    } catch (error) {
      throw error instanceof UserError ? new UserError(`Nothing was changed. ${error.message}`) : error;
    }
    const skills = readdirSync(join(source, technology.skillsFolder));
    // Only what the template produced, so that nothing is deleted without a copy to put in its place.
    const paths = [...technology.guides, ...skills.map((skill) => `${technology.skillsFolder}/${skill}`)].filter(
      (path) => existsSync(join(source, path)),
    );
    checkCommitted(paths);
    for (const path of paths) {
      // A skill is replaced as a whole, so that files removed from it go away too.
      remove(path);
      cpSync(join(source, path), path, { recursive: true });
    }
  } finally {
    remove(work);
  }
  return technology.skillsFolder;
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
