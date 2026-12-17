# App.Template

Read [AGENTS.md](AGENTS.md) for the structure and how to add a feature.

## Run it

Needs the .NET 10 SDK or later, and Docker.

```bash
docker compose up -d
dotnet run --project src/App.Template.Api
```

The API opens at http://localhost:5080/scalar. In Development it applies the migrations on startup.

## Test it

```bash
dotnet test
```

CI uses `bash scripts/run-tests.sh`, which runs each test project directly. Use it too if your SDK finds no tests. Integration tests start their own PostgreSQL, so Docker must be running.

## Set up GitHub

If Git rejects the first push because of the `workflow` scope, run `gh auth refresh -h github.com -s workflow`: the GitHub CLI does not ask for it by default.

After that push, run this once. It needs the [GitHub CLI](https://cli.github.com) and asks before changing anything:

```bash
bash scripts/setup-github.sh     # add a number to require that many approvals
```

From then on, merged pull requests prepare the next release by themselves. [docs/conventions.md](docs/conventions.md) explains titles, versions and documentation. To release, open the release pull request, press "Approve workflows to run", wait for the checks and merge it.

## Before production

- Add authentication: every endpoint is public. The `dotnet-auth` skill covers it.
- Run the migrations as a deployment step, for example with `dotnet ef migrations bundle`.
- Set `ConnectionStrings__Default` as an environment variable or secret.
