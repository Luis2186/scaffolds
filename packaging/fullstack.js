// Joins a .NET template and a React template in one project: backend/, frontend/, and in the root what belongs to both.
// Nothing is copied from the templates into templates/fullstack: this creates both projects and moves their files.
// Each step fails when a template no longer has what it expects, so that a change there cannot produce half a project.
import { cpSync, existsSync, mkdirSync, readdirSync, readFileSync, renameSync, rmdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { UserError } from './shared.js';

// What GitHub, Git and Claude Code read only from the root of a repository, and what is about the whole project.
const shared = [
  '.claude',
  '.gitattributes',
  '.github',
  '.gitleaks.toml',
  '.release-please-manifest.json',
  'docs/decisions',
  'release-please-config.json',
  'scripts/setup-github.sh',
];
// The two technologies need different content in these, so templates/fullstack or this file writes them.
const joined = ['.github/dependabot.yml', '.github/workflows/audit.yml', '.github/workflows/ci.yml', 'release-please-config.json'];

// Acme.Ads and AcmeAds are acme-ads for npm.
export function webName(name) {
  return name
    .replace(/([a-z0-9])([A-Z])/g, '$1-$2')
    .replace(/[._]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .toLowerCase();
}

export function checkNames(name, web) {
  try {
    web.technology.checkName(webName(name));
  } catch (error) {
    if (!(error instanceof UserError)) throw error;
    throw new UserError(`'${name}' cannot be the name of a project with a frontend. ${error.message}`);
  }
}

export function createFullstack({ backend, web, name, sample, overlay, output = name }) {
  const at = (...path) => join(output, ...path);
  const api = `backend/src/${name}.Api`;
  mkdirSync(output);
  backend.technology.create({ template: backend.name, name, sample, folder: backend.folder, output: at('backend') });
  web.technology.create({ template: web.name, name: webName(name), folder: web.folder, output: at('frontend') });

  const dependabot = joinDependabot(read(at('backend/.github/dependabot.yml')), read(at('frontend/.github/dependabot.yml')));
  const release = joinRelease(read(at('backend/release-please-config.json')));
  for (const path of shared) {
    moveToRoot(output, 'backend', path);
    moveToRoot(output, 'frontend', path);
  }
  // One compose file, one image and one README for the whole application. The API serves the pages, so nginx goes away.
  move(at('backend/docker-compose.yml'), at('docker-compose.yml'));
  for (const path of [
    `${api}/Dockerfile`,
    'backend/.dockerignore',
    'backend/README.md',
    'frontend/.dockerignore',
    'frontend/Dockerfile',
    'frontend/README.md',
    'frontend/nginx',
  ]) {
    rmSync(at(path), { recursive: true }); // without force: a missing path is an error
  }

  copyOverlay(overlay, output, name);
  // The document and the client of the example, which scripts/update-fullstack-api.sh writes.
  if (sample) copyOverlay(`${overlay}-samples/${backend.name}`, output, name);
  writeFileSync(at('.github/dependabot.yml'), dependabot);
  writeFileSync(at('release-please-config.json'), release);
  adapt(at(api, 'Program.cs'), [
    ['builder.AddApiDefaults();\n', 'builder.SupportDocumentGeneration();\nbuilder.AddApiDefaults();\nbuilder.AddFrontend();\n'],
    ['app.UseApiDefaults();\n', 'app.UseFrontend();\napp.UseApiDefaults();\n'],
  ]);
  const openApi = /( *<PackageVersion Include=")Microsoft\.AspNetCore\.OpenApi(" Version="[^"]+" \/>\n)/;
  const [line, before, after] = openApi.exec(read(at('backend/Directory.Packages.props'))) ?? [];
  if (!line) throw new Error('The .NET template has no version of Microsoft.AspNetCore.OpenApi');
  // Both packages are released together, with the same version.
  adapt(at('backend/Directory.Packages.props'), [[line, `${line}${before}Microsoft.Extensions.ApiDescription.Server${after}`]]);
  adapt(at('frontend/orval.config.ts'), [
    ['its OpenAPI document: pnpm generate:api.', 'its OpenAPI document: bash scripts/generate-api.sh, in the root.'],
    ['"./openapi/v1.json"', '"../openapi/v1.json"'],
  ]);
  adapt(at('frontend/vite.config.ts'), [
    [
      '    port: 5173,\n    strictPort: true,\n',
      '    port: 5173,\n    strictPort: true,\n    // The browser sees one origin, as in production, where the API serves the pages.\n    proxy: { "/api": "http://localhost:5080" },\n',
    ],
  ]);
  adapt(at('frontend/playwright.config.ts'), [
    [
      'export default defineConfig({\n',
      '// Without that database it would use, and migrate, the one of development.\n' +
        'if (!process.env.ConnectionStrings__Default) throw new Error("Run it with: bash scripts/e2e.sh, from the root of the repository.");\n\n' +
        'export default defineConfig({\n',
    ],
    [
      '// The tests run against the production build, served the way vite preview serves it.\n',
      '// The tests run against the published application, which serves the pages and the API. scripts/e2e.sh gives it a database.\n',
    ],
    ['    baseURL: "http://localhost:4173",\n', '    baseURL: "http://localhost:5081",\n'],
    [
      '    command: "pnpm build && pnpm preview",\n    url: "http://localhost:4173",\n',
      `    command: "dotnet publish src/${name}.Api -c Release -o ../artifacts/app && cd ../artifacts/app && dotnet ${name}.Api.dll",\n` +
        '    cwd: "../backend",\n    // Development applies the migrations on startup.\n' +
        '    env: { ASPNETCORE_ENVIRONMENT: "Development", ASPNETCORE_URLS: "http://localhost:5081" },\n' +
        '    url: "http://localhost:5081/health/ready",\n',
    ],
    ['    reuseExistingServer: !process.env.CI,\n    timeout: 120_000,\n', '    timeout: 300_000,\n'],
  ]);
  adapt(at('frontend/docs/conventions.md'), [
    ['run against the production build.', 'run against the published application, with its own database.'],
    ['the e2e tests themselves (`pnpm e2e`)', 'the e2e tests themselves (`bash scripts/e2e.sh`, in the root of the repository)'],
  ]);
  adapt(at('frontend/AGENTS.md'), [
    [
      'Copy the OpenAPI document of the API to `openapi/v1.json` with a command (`cp`, `curl`) and run `pnpm generate:api`: it writes one function',
      'Run `bash scripts/generate-api.sh` in the root of the repository: it writes `openapi/v1.json` and one function',
    ],
    ['e2e/                    Playwright tests, against the production build\n', 'e2e/                    Playwright tests, against the published application and its database\n'],
    ['nginx/                  How the container serves the build, with its security headers\n', ''],
    [
      ' so the whole application is static files that any web server can deliver.',
      ' so the frontend is static files, which the API in `../backend` serves.',
    ],
    [
      '3. In development, add a `server.proxy` in `vite.config.ts`, so that the browser calls the same origin.\n4. In production, if the API has another origin, set it in `output.baseUrl` of `orval.config.ts`, because the client calls relative addresses, and add it to `connect-src` in `nginx/headers.conf`.\n',
      '3. Call it with a relative address, such as `/api/v1/orders`: the pages and the API have the same origin, in development and in production.\n',
    ],
  ]);
}

function read(file) {
  return readFileSync(file, 'utf8');
}

function move(from, to) {
  mkdirSync(dirname(to), { recursive: true });
  renameSync(from, to);
}

// Moves a file or folder of a part to the root. A file that both parts have must be the same in both.
function moveToRoot(output, part, path) {
  const from = join(output, part, path);
  const files = readdirSync(dirname(from), { withFileTypes: true }).find((entry) => entry.name === path.split('/').at(-1));
  if (!files) throw new Error(`${part} has no ${path}`);
  if (files.isDirectory()) {
    for (const name of readdirSync(from)) moveToRoot(output, part, `${path}/${name}`);
    return;
  }
  const to = join(output, path);
  if (existsSync(to) && !joined.includes(path) && !readFileSync(from).equals(readFileSync(to))) {
    throw new Error(`${path} is different in the .NET and the React template, so it cannot be shared`);
  }
  move(from, to);
  // No empty folders are left behind.
  for (let folder = dirname(from); readdirSync(folder).length === 0; folder = dirname(folder)) rmdirSync(folder);
}

// Changes exact pieces of a file. Each one must be there once.
function adapt(file, changes) {
  let text = read(file);
  for (const [from, to] of changes) {
    if (text.split(from).length !== 2) throw new Error(`${file} should have this once:\n${from}`);
    text = text.replace(from, () => to);
  }
  writeFileSync(file, text);
}

// templates/fullstack, with the names of the project in the paths and in the text.
function copyOverlay(overlay, output, name) {
  const named = (text) => text.replaceAll('App.Template', name).replaceAll('app-template', webName(name));
  for (const entry of readdirSync(overlay, { withFileTypes: true, recursive: true })) {
    if (!entry.isFile()) continue;
    const from = join(entry.parentPath, entry.name);
    // npm leaves .gitignore out of a package, so it has no dot in the template.
    const path = named(from.slice(overlay.length + 1)).replace(/^gitignore$/, '.gitignore');
    const to = join(output, path);
    mkdirSync(dirname(to), { recursive: true });
    cpSync(from, to);
    const text = read(to);
    writeFileSync(to, named(text));
  }
}

// The entries of both files, each in the folder of its part. The image is one, in the root, and so are the workflows.
function joinDependabot(backend, frontend) {
  const entries = (text) => text.split(/^(?=  - package-ecosystem: )/m);
  const [header, ...ofBackend] = entries(backend);
  const [, ...ofFrontend] = entries(frontend);
  const all = new Map([...ofFrontend, ...ofBackend].map((entry) => [/package-ecosystem: (\S+)/.exec(entry)[1], entry]));
  const folders = { nuget: '/backend', npm: '/frontend', docker: '/', 'github-actions': '/' };
  const unknown = [...all.keys()].filter((ecosystem) => !(ecosystem in folders));
  if (unknown.length > 0) throw new Error(`Dependabot updates ${unknown}, which has no folder in a project with two parts`);
  return header + Object.entries(folders).map(([ecosystem, folder]) => {
    const entry = all.get(ecosystem);
    if (!entry?.includes('    directory: /\n')) throw new Error(`Dependabot has no ${ecosystem} entry for the root`);
    return entry.replace('    directory: /\n', `    directory: ${folder}\n`);
  }).join('');
}

// One version for both parts, written where each one keeps it.
function joinRelease(backend) {
  const config = JSON.parse(backend);
  const files = config.packages['.']['extra-files'];
  if (files?.length !== 1 || files[0].path !== 'Directory.Build.props') throw new Error('The .NET template keeps its version somewhere else');
  files[0].path = 'backend/Directory.Build.props';
  files.push({ type: 'json', path: 'frontend/package.json', jsonpath: '$.version' });
  return `${JSON.stringify(config, null, 2)}\n`;
}
