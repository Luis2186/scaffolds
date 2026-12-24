# Scaffolds

Templates for starting projects with one command: four for .NET 10, one per architecture, and two for React. Each one includes the structure, tests, Docker, CI, an agent guide and the skills it needs.

## Create a project

```bash
pnpm dlx github:Luis2186/scaffolds dotnet-clean Acme.Ads
```

That is all: it creates the project in the folder `Acme.Ads` and leaves nothing installed. Without a template or a name, it asks for them. With npm, use `npx` instead of `pnpm dlx`.

To see the templates, by technology, and when to choose each one:

```bash
pnpm dlx github:Luis2186/scaffolds list
```

For .NET, use a PascalCase name, with dots if you want them. Hyphens are not valid in C# namespaces. For React, use lowercase letters, numbers and hyphens, such as `acme-ads`.

You need Node.js 22 or later. The .NET templates also need the .NET SDK 10 or later, and the React projects need pnpm to run. You do not need an account.

pnpm reuses what it downloaded for a day, so a template published since your last run may be missing. To always get the newest version, run this once:

```bash
pnpm config set dlx-cache-max-age 0 --global
```

Each `pnpm dlx` then downloads again, which takes a few more seconds. To skip the copy for a single run instead, use `pnpm --config.dlx-cache-max-age=0 dlx github:Luis2186/scaffolds list`.

### A backend and a frontend in one project

Add `--web react-spa` to any .NET template:

```bash
pnpm dlx github:Luis2186/scaffolds dotnet-clean Acme.Ads --web react-spa
```

The API is in `backend/` and the React application in `frontend/`, each with the structure, rules and tests of its template. They work as one application:

- in development, one command starts the database, the API and the frontend, and the browser sees one origin, so there is no CORS;
- `dotnet publish` builds the frontend and includes it: one application to deploy, wherever ASP.NET Core runs;
- the TypeScript client of the API is generated from its OpenAPI document (`bash scripts/generate-api.sh`), and CI fails when an endpoint changed and the client did not;
- one repository, one version and one CI, which also tests the published application in a browser.

It needs Node.js and pnpm besides the .NET SDK. `scaffolds skills` does not support these projects yet.

### Without Node.js

Download the template from the [latest release](https://github.com/Luis2186/scaffolds/releases/latest). The .NET templates have one file each:

```bash
dotnet new install ./dotnet-clean.nupkg
dotnet new dotnet-clean -n Acme.Ads
```

The first command is needed once. To update, run `dotnet new uninstall dotnet-clean` before installing the new file, because .NET keeps both versions.

## Bring the skills to an existing project

In the folder of the project, run:

```bash
pnpm dlx github:Luis2186/scaffolds skills dotnet-vsa
```

It copies what a new project of that template gets for the AI, and nothing else:

- the skills, in `.claude/skills/`;
- the guides: `AGENTS.md`, `CLAUDE.md`, `GEMINI.md` and `docs/conventions.md`;
- the Claude Code hooks, in `.claude/hooks/`, added to `.claude/settings.json`.

Commit them, so that the whole team has them. To update them, run it again.

- **It replaces** those files, the skills and the hook scripts of the template. Skills and hooks with other names stay as they are. In `.claude/settings.json` it only adds the hooks of the template: the other settings and hooks of the project stay.
- **The hooks run the checks the project has**: its oxlint after an edit, and its `lint`, `typecheck` and `test` scripts before finishing, with its package manager. For .NET, the build after an edit, and `scripts/run-tests.sh` or `dotnet test` before finishing. A check the project does not have is skipped.
- **It needs Git**, and it does nothing if one of those files has changes that are not committed. Review the update with `git diff`, and undo what you do not want.
- **The guides use the name of the project**. For .NET it takes it from the only `.sln` or `.slnx` file of the folder, and for React from `package.json`. If there is none, add `--name`, for example `--name Acme.Ads`.

For .NET it needs the .NET SDK, because it prepares the files from the template.

## Install your personal skills

On Windows, use Git Bash:

```bash
curl -fsSL https://github.com/Luis2186/scaffolds/releases/latest/download/scaffold-skills.tar.gz | tar -xz
bash scaffold-skills/scripts/install-skills.sh
```

It installs two skills in Claude Code, for all your projects. Run the same commands to update them:

- `release-versioning`: branches, pull request titles, versions, releases and failing checks.
- `docs-after-change`: what to document when a change is finished, and how.

To change them, edit `skills/` in this repository, because the installed copy is replaced. Checks and releases do not depend on them: GitHub runs those from each project.

## Which .NET template

Choose by what will hurt most, not by the type of system.

| Template | Choose it when | What it costs |
|---|---|---|
| `dotnet-layered` | It mostly saves and shows data | Rules depend on the database model |
| `dotnet-clean` | The business rules are complex and a mistake is expensive | More projects, interfaces and mapping |
| `dotnet-vsa` | There are many features and they change often | Some repetition, and discipline with shared code |
| `dotnet-modular` | There are several areas with their own language and rules | Boundaries to keep, and events instead of joins |

If you are not sure, start with the simplest one that solves a problem you already have.

Projects start clean: structure, cross-cutting pieces and tests, with no business code.

## What every project checks by itself

The rules of `docs/conventions.md` are checked by tools, not by memory. A project that breaks one does not build, lint or pass its tests, and its CI blocks the pull request.

| Check | .NET | React |
|---|---|---|
| Architecture | Architecture tests per template | oxlint rule `project/feature-boundaries` (local plugin) |
| A call is not an argument of another call | Analyzer `CONV001` | oxlint rule `project/no-nested-calls` (local plugin) |
| Suppressions need a reason, no skipped tests | Analyzers `CONV004`-`CONV006`, build settings tests | oxlint rule `project/disable-reason`, `project/restricted-syntax` (local plugin) |
| Other conventions | Analyzers, banned APIs (`DateTime.UtcNow`), row version tests | Restricted APIs (`useMemo`), Tailwind theme values |
| Secrets | gitleaks in CI | gitleaks in CI |

Each project also brings Claude Code hooks in `.claude/settings.json`. They do not hold rules; they run the same tools at the right moment and send the errors back to the agent:

- before writing a file: refuse secrets, hand edits to lockfiles and the EF model snapshot, and changes to a migration already on `main`;
- before a command: refuse force pushes, `git reset --hard`, `rm -rf` outside the project and reading `.env`; before reading a file: refuse `.env`;
- after editing a file: lint it (React) or build its project (.NET);
- before finishing: if code changed, run lint, types and tests (React) or every test project (.NET).

## Which React template

| Template | Choose it when | What it costs |
|---|---|---|
| `react-spa` | A panel or back office behind a login, where search engines do not matter | The first visit downloads the JavaScript before showing anything |
| `react-next` | A public site that must load fast and appear in search results | A Node.js server, and the line between server and client code to learn |

Both use React 19 with the React Compiler, TypeScript, Tailwind 4, TanStack Query, React Hook Form with Zod, Vitest, Playwright with accessibility checks, and pnpm with defenses against compromised packages. Each has a home page and a not-found page; there is no `--sample` for React.

## See an example working

Add `--sample` to get the same project with a small Orders example. It is for studying, not for starting a real system.

```bash
pnpm dlx github:Luis2186/scaffolds dotnet-vsa Demo --sample
```

The example does the same in the four templates and passes the same HTTP tests, so what changes is only the organization. Follow "cancel order" in each one:

| Template | Where the rule lives | Who coordinates |
|---|---|---|
| Layered | `OrderService` | `OrderService` |
| Clean | `Order.Cancel()` | `CancelOrderHandler`, through `IOrderRepository` |
| Vertical slice | `Order.Cancel()` | `CancelOrderHandler`, with the `DbContext` |
| Modular | `Order.Cancel(now)`, which also records an event | `CancelOrderHandler`, and Notifications reacts later |

## Maintain them

```text
templates/<technology>/<name>/    One template. templates/dotnet/clean is dotnet-clean
templates/<technology>/_shared/   What every project of that technology gets
templates/fullstack/              What a project with --web adds to its two templates. packaging/fullstack.js joins them
templates/fullstack-samples/      The generated API clients of the examples. Update them with scripts/update-fullstack-api.sh
skills/                           Skills installed once per person, not copied into projects
packaging/                        The command that creates projects, and the installable files
scripts/                          Test, pack, and install or refresh skills
```

- `bash scripts/test-templates.sh` generates, builds and tests every template: the .NET ones clean and with the sample, the React ones with their lint, types, unit and end-to-end tests. It needs Docker, Node.js and pnpm. Run it after any change. To test only some, name them: `bash scripts/test-templates.sh vsa react-next`.
- To try a change to a .NET template, install the folder: `dotnet new install ./templates/dotnet`. .NET then reads it directly. Remove it with `dotnet new uninstall ./templates/dotnet`.
- To publish, merge the release pull request. It opens by itself after a `feat` or `fix`; press "Approve workflows to run" in it and wait for the checks. The release then gets one file per .NET template.
- `bash scripts/test-hooks.sh` tests the Claude Code hooks, which are the same file in both technologies (`test-templates.sh` also runs it and checks the copies match).
- `bash scripts/sync-skills.sh` refreshes the bundled skills from `~/.claude/skills`. Projects already created keep their copy.

### Add a template

Create its folder in `templates/<technology>/` with a `scaffold.json`. The list shows it from then on:

```json
{
  "order": 1,
  "useWhen": "The business rules are complex and a mistake is expensive"
}
```

For React, `scaffold.json` also lists the skill groups of `templates/react/_shared/skills` that the template gets, such as `"skills": ["core", "next"]`. A project is `_shared/root`, then the template folder, then those skills. Write the project name as `app-template`: creating a project replaces it. Commit the `pnpm-lock.yaml` of the template, because its CI installs with `--frozen-lockfile`.

For .NET, its `.template.config/template.json` must also:

- have a `shortName` equal to the name in the list, such as `dotnet-clean`;
- exclude `scaffold.json`, so that it does not reach the projects.

`test-templates.sh` fails if one of these is missing. A new technology also needs a file in `packaging/technologies/`, added to the list at the top of `packaging/create.js`. It says which tools it needs, which names are valid and how to create the project, so a template only asks for the tools of its own technology. `dotnet.js` is the example.

## License

[MIT](LICENSE). Each skill states its own license in its `SKILL.md`.

The projects you create are yours. You can license them as you want, and the code that comes from the templates does not need the notice of this repository.
