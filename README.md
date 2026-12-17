# Scaffolds

Templates for starting projects with one command. Today there are four for .NET 10, one per architecture. Each one includes the structure, tests, Docker, CI, an agent guide and the skills it needs.

## Create a project

```bash
pnpm dlx github:Luis2186/scaffolds dotnet-clean Acme.Ads
```

That is all: it creates the project in the folder `Acme.Ads` and leaves nothing installed. Without a template or a name, it asks for them. With npm, use `npx` instead of `pnpm dlx`.

To see the templates, by technology, and when to choose each one:

```bash
pnpm dlx github:Luis2186/scaffolds list
```

For .NET, use a PascalCase name, with dots if you want them. Hyphens are not valid in C# namespaces.

You need Node.js 20 or later, and for the .NET templates, the .NET SDK 10 or later. You do not need an account.

You get the newest version, although pnpm reuses its copy for a day. To skip that copy, set `PNPM_CONFIG_DLX_CACHE_MAX_AGE` to `0` for the command.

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
- the guides: `AGENTS.md`, `CLAUDE.md`, `GEMINI.md` and `docs/conventions.md`.

Commit them, so that the whole team has them. To update them, run it again.

- **It replaces** those files and the skills of the template. Skills with other names stay as they are.
- **It needs Git**, and it does nothing if one of those files has changes that are not committed. Review the update with `git diff`, and undo what you do not want.
- **The guides use the name of the project**, which it takes from the only `.sln` or `.slnx` file of the folder. If there is none, or there are several, add `--name Acme.Ads`.

It needs the .NET SDK, because it prepares the files from the template.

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
skills/                           Skills installed once per person, not copied into projects
packaging/                        The command that creates projects, and the installable files
scripts/                          Test, pack, and install or refresh skills
```

- `bash scripts/test-templates.sh` generates, builds and tests every .NET template, clean and with the sample. It needs Docker and Node.js. Run it after any change.
- To try a change, install the folder: `dotnet new install ./templates/dotnet`. .NET then reads it directly. Remove it with `dotnet new uninstall ./templates/dotnet`.
- To publish, merge the release pull request. It opens by itself after a `feat` or `fix`; press "Approve workflows to run" in it and wait for the checks. The release then gets one file per .NET template.
- `bash scripts/sync-skills.sh` refreshes the bundled skills from `~/.claude/skills`. Projects already created keep their copy.

### Add a template

Create its folder in `templates/<technology>/` with a `scaffold.json`. The list shows it from then on:

```json
{
  "order": 1,
  "useWhen": "The business rules are complex and a mistake is expensive"
}
```

For .NET, its `.template.config/template.json` must also:

- have a `shortName` equal to the name in the list, such as `dotnet-clean`;
- exclude `scaffold.json`, so that it does not reach the projects.

`test-templates.sh` fails if one of these is missing. A new technology also needs a file in `packaging/technologies/`, added to the list at the top of `packaging/create.js`. It says which tools it needs, which names are valid and how to create the project, so a template only asks for the tools of its own technology. `dotnet.js` is the example.

## License

[MIT](LICENSE). Each skill states its own license in its `SKILL.md`.

The projects you create are yours. You can license them as you want, and the code that comes from the templates does not need the notice of this repository.
