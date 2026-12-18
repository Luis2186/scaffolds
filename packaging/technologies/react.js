import { cpSync, existsSync, readdirSync, readFileSync, renameSync, writeFileSync } from 'node:fs';
import { basename, join } from 'node:path';
import { UserError } from '../shared.js';

export const label = 'React';
export const exampleName = 'acme-ads';
export const hasSample = false;

// What the skills command copies from a new project: the guides that the AI reads, and the skills.
export const guides = ['AGENTS.md', 'CLAUDE.md', 'GEMINI.md', 'docs/conventions.md'];
export const skillsFolder = '.claude/skills';

// The templates write the project name as this word, and creating a project replaces it.
const placeholder = 'app-template';
// npm leaves files with these names out of a package, so the templates keep them without the dot.
const dotFiles = ['gitignore', 'npmrc'];

// The name that the guides use, from the package.json of the folder.
export function findName(folder) {
  const file = join(folder, 'package.json');
  if (!existsSync(file)) return undefined;
  let name;
  try {
    ({ name } = JSON.parse(readFileSync(file, 'utf8')));
  } catch (error) {
    throw new UserError(`Could not read the name in package.json.\n${error.message}`);
  }
  return typeof name === 'string' ? name : undefined;
}

export function checkName(name) {
  if (!/^[a-z][a-z0-9]*(-[a-z0-9]+)*$/.test(name)) {
    throw new UserError(
      `'${name}' is not a valid name. Use lowercase letters, numbers and hyphens, for example ${exampleName}.`,
    );
  }
}

// Creating a project needs only Node.js, which already runs this. The project itself needs pnpm.
export function checkTools() {}

// templates/react/_shared/root, then the files of the template, then the skill groups that its scaffold.json names.
export function create({ template, name, folder, output = name }) {
  const source = join(folder, template.replace(/^react-/, ''));
  const { skills = [] } = JSON.parse(readFileSync(join(source, 'scaffold.json'), 'utf8'));

  cpSync(join(folder, '_shared', 'root'), output, { recursive: true });
  cpSync(source, output, { recursive: true, filter: (path) => basename(path) !== 'scaffold.json' });
  for (const group of skills) {
    cpSync(join(folder, '_shared', 'skills', group), join(output, skillsFolder), { recursive: true });
  }
  for (const file of dotFiles) {
    if (existsSync(join(output, file))) renameSync(join(output, file), join(output, `.${file}`));
  }
  replacePlaceholder(output, name);
}

// Only in text: a file that is not valid UTF-8, such as an image, is left as it is.
function replacePlaceholder(folder, name) {
  const utf8 = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true });
  for (const entry of readdirSync(folder, { withFileTypes: true, recursive: true })) {
    if (!entry.isFile()) continue;
    const file = join(entry.parentPath, entry.name);
    let text;
    try {
      text = utf8.decode(readFileSync(file));
    } catch {
      continue;
    }
    if (text.includes(placeholder)) writeFileSync(file, text.replaceAll(placeholder, name));
  }
}
