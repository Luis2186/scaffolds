# Conventions

These rules are the same for every architecture. [AGENTS.md](../AGENTS.md) holds what is specific to this one.

## Code

- **Expected failures return `Result`.** A business refusal is a `Result`; a lost database connection is an exception.
- **Only `ResultExtensions` turns an `Error` into HTTP.** Endpoints call `ToHttp(...)` and never build error responses.
- **The OpenAPI document takes each success from the code.** Return `TypedResults`, directly or through `ToHttp`, and never declare it with `.Produces`, which can say something else. Declare only the errors, with `.ProducesProblem`. *Checked by:* `BannedSymbols.txt`.
- **Error codes are part of the API contract.** Name them `<Entities>.<Reason>` and do not rename them.
- **Input shape is checked by a validator**, through `.WithValidation<T>()`. Business rules are not validators.
- **Pass the `CancellationToken`** to every async call.
- **Each request writes one canonical log line** (skill `dotnet-logging`). Its fields are `RequestMethod`, `RequestPath`, `StatusCode`, `Elapsed`, `Endpoint` (the route template), `UserId` and, when refused, `ErrorCode`. Add fields with `IDiagnosticContext.Set`, list them here first, and never rename one.
- **Read the time from `TimeProvider`**, never from `DateTime.UtcNow`.
- **Entities that can be edited have a row version**, so two simultaneous changes give a 409 and not a lost update.
- **Warnings are errors, and the answer is to fix them.** Do not make the build pass by hiding a finding: `NoWarn`, `#pragma warning disable`, `SuppressMessage`, a lower severity in `.editorconfig`, a skipped test or a weaker build setting.
- If a rule is wrong for a case, relax it only there, with the reason beside it. An agent asks before doing it.
- A package with a known vulnerability is a warning in the build and an error in the `Audit` workflow. Update it soon, in its own pull request.

### Who checks each rule

A tool fails the build or the tests for every rule it can check with certainty. What no tool can judge (a good name, a comment that helps) is left to the skills and the review.

| Rule | Checked by |
|---|---|
| A call is not an argument of another call: assign the result to a variable first, so `Average(Sum(2, 2))` becomes `sum = Sum(2, 2)` and `Average(sum)`. Method chains, lambdas, initializers, `nameof` and `typeof` are fine | Analyzer `CONV001` in `src/App.Template.Analyzers` |
| Only `ResultExtensions` turns an `Error` into HTTP | Analyzer `CONV002`: `Results.Problem` and `TypedResults.Problem` (and `ValidationProblem`) outside it are errors |
| Error codes are `<Entities>.<Reason>` | Analyzer `CONV003` |
| A relaxed rule has its reason beside it | Analyzer `CONV004` (`#pragma warning disable` needs a comment on the same line) and `CONV005` (`[SuppressMessage]` needs a `Justification`) |
| No skipped tests | Analyzer `CONV006` (`Skip =` on a test attribute) |
| Read the time from `TimeProvider`, log through `ILogger` | `BannedSymbols.txt` and rule `RS0030`: `DateTime.Now`, `UtcNow`, `Today`, `DateTimeOffset.Now`, `UtcNow` and `Console.Write` are errors |
| Warnings are errors; no `NoWarn`, no lower severity in `.editorconfig` | `TreatWarningsAsErrors`, and `BuildSettingsTests` for `NoWarn`, weaker build settings and lowered `.editorconfig` rules |
| Entities that can be edited have a row version | `RowVersionTests`, with its list of exceptions in `RowVersionExclusions` |
| Pass the `CancellationToken` to every async call | Rule `CA2016` |
| Structure: layers, folders, names and dependencies that `AGENTS.md` describes | The architecture tests |

The analyzers have their own tests in `tests/App.Template.AnalyzerTests`: each rule has a case it flags and the cases it allows. The editor shows the analyzer errors, and `scripts/run-tests.sh` runs all of this.

## Tests

- Unit tests cover the rules. Integration tests cover HTTP and the real PostgreSQL.
- Integration tests share one database and run in parallel: each test creates its own data.
- Architecture tests protect the structure. If one fails, fix the dependency, not the test.

## Versions and GitHub

`main` is always ready to release. Every change reaches it through a pull request, merged by squash, so **the title of the pull request becomes the commit, and the commit decides the version**.

| Title | Version | When |
|---|---|---|
| `fix: ...` or `perf: ...` | 1.4.2 to 1.4.3 | Corrects or speeds up something that already existed |
| `feat: ...` | 1.4.2 to 1.5.0 | Adds something, and nothing that worked stops working |
| `feat!: ...` or `fix!: ...` | 1.4.2 to 2.0.0 | Someone who uses the API has to change their code |
| `revert: ...` | 1.4.2 to 1.4.3 | Undoes an earlier change |
| `docs:`, `refactor:`, `test:`, `build:`, `ci:`, `chore:` | No release | Users do not notice it |

Before 1.0.0, a `!` change raises the minor version: 0.4.2 to 0.5.0. Only the title counts: the description is not kept in the commit, so mark a breaking change with `!` and not with a note.

Each push to `main` updates a release pull request with the next version and the changelog. When you want to release, press "Approve workflows to run" in it, wait for the checks and merge it: that creates the tag and the GitHub release. GitHub asks for that approval because a workflow opened the pull request. Never edit the version or `CHANGELOG.md` by hand.

To publish 1.0.0, add `"release-as": "1.0.0"` next to `"release-type"` in `release-please-config.json`, in a `feat:` pull request. Remove that line after the release, or every version will be 1.0.0.

The `release-versioning` skill guides all of this, and what to do when a check fails.

## Documentation

Write it when the code is finished and **before merging, in the same pull request**. Update what the change made outdated, and nothing else: `README.md` to run it, `AGENTS.md` for the structure, this file for the rules, `.WithSummary(...)` for an endpoint, and `docs/decisions` for a choice that is hard to undo. Decisions are not rewritten: add another and mark the old one as replaced. The `docs-after-change` skill guides it.

## Hooks

`.claude/settings.json` runs the checks of this project for Claude Code at the right moment, and sends what fails back to the agent. Before writing a file it refuses secrets, hand edits to generated files (lockfiles, the EF model snapshot) and changes to a migration already on `main`. Before a command it refuses force pushes, `git reset --hard`, `rm -rf` outside the project and reading `.env`. After an edit it lints or builds what changed, and before finishing it runs the project's checks (lint, types and tests) if code changed. The hooks hold no rules of their own: change a rule in its tool, not in a hook.

## Skills

The skills in `.claude/skills` describe general practice. **When a skill and this project differ, this project wins.** Known differences:

- There is no Mediator. Endpoints receive their handler or service directly.
- IDs are plain `Guid` values created with `Guid.CreateVersion7`.

Add Mediator when the same step (logging, transactions, permissions) has to be repeated in many handlers. Until then it only hides which code runs.

| Task | Skill |
|---|---|
| Endpoints, errors, versioning, OpenAPI | `vsa-api` |
| EF Core mappings, migrations, concurrency | `dotnet-ef` |
| Indexes and PostgreSQL specifics | `dotnet-postgres` |
| Validation rules | `dotnet-validation` |
| Any test | `dotnet-testing` |
| Login, permissions, tokens | `dotnet-auth` |
| Anything sensitive to security | `dotnet-security` |
| Logs, metrics, traces | `dotnet-logging` |
| Caching | `dotnet-caching` |
| Calls to other HTTP APIs | `dotnet-http-clients` |
| Hosted services and scheduled jobs | `dotnet-background-jobs` |
| Measuring and improving performance | `dotnet-performance` |
| The OpenAPI document and the clients generated from it | `api-contract` |
| Naming and C# style | `dotnet-code-conventions` |
| Design decisions | `dotnet-design-principles` |
| Dockerfile and Compose | `docker` |
| CI workflows | `github-actions` |

`release-versioning` and `docs-after-change` are not copied here: they are installed once per person from the Scaffolds repository, so every project uses the latest version.

## Migrations

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project <project with the DbContext> --startup-project src/App.Template.Api --output-dir Persistence/Migrations
```
