# App.Template

An API in .NET (`backend/`) and a frontend in React (`frontend/`), deployed as one application. Read [AGENTS.md](AGENTS.md) for the structure.

## Run it

Needs the .NET 10 SDK or later, Docker, Node.js 22 or later and [pnpm](https://pnpm.io/installation) 10 or later.

```bash
node scripts/dev.mjs
```

It starts the database, the API and the frontend. Open http://localhost:5173. The API has its reference at http://localhost:5080/scalar, and in Development it applies the migrations on startup.

## Test it

```bash
bash backend/scripts/run-tests.sh
bash scripts/check-frontend.sh
bash scripts/generate-api.sh --check                   # the client of the frontend is the one of this API
pnpm --dir frontend exec playwright install chromium   # once
bash scripts/e2e.sh
```

The tests of the API start their own PostgreSQL, so Docker must be running. On Windows, use Git Bash.

## Publish it

```bash
cd backend
dotnet publish src/App.Template.Api -c Release -o ../artifacts/app
```

`artifacts/app` is the whole application, with the frontend in `wwwroot`. It runs wherever ASP.NET Core does. For a container:

```bash
docker build -t app-template .
```

## Set up GitHub

If Git rejects the first push because of the `workflow` scope, run `gh auth refresh -h github.com -s workflow`: the GitHub CLI does not ask for it by default.

After that push, run this once. It needs the [GitHub CLI](https://cli.github.com) and asks before changing anything:

```bash
bash scripts/setup-github.sh     # add a number to require that many approvals
```

From then on, merged pull requests prepare the next release by themselves, with one version for both parts. [backend/docs/conventions.md](backend/docs/conventions.md) explains titles, versions and documentation. To release, open the release pull request, press "Approve workflows to run", wait for the checks and merge it.

## Before production

- Add authentication: every endpoint and page is public. The `dotnet-auth` and `frontend-security` skills cover it.
- Run the migrations as a deployment step, for example with `dotnet ef migrations bundle`.
- Set `ConnectionStrings__Default` as an environment variable or secret.
