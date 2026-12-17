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
    const paths = [...technology.guides, ...skills.map((skill) => `${technology.skillsFolder}/${skill}`)];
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

function checkCommitted(paths) {
  const { stdout } = git(['status', '--porcelain', '--', ...paths.filter((path) => existsSync(path))]);
  if (stdout.trim()) {
    throw new UserError(`These files have changes that are not committed. Commit them first:\n${stdout.trimEnd()}`);
  }
}
