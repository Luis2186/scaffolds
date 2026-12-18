# app-template

Read [AGENTS.md](AGENTS.md) for the structure and how to add a page.

## Run it

Needs [pnpm](https://pnpm.io/installation) 10 or later. pnpm downloads the Node.js version of `package.json` by itself.

```bash
pnpm install
pnpm dev
```

The application opens at http://localhost:5173.

## Test it

```bash
pnpm lint
pnpm typecheck
pnpm test
pnpm exec playwright install chromium   # once
pnpm e2e
```

## Run the container

```bash
docker build -t app-template .
docker run --rm -p 8080:8080 app-template
```

It opens at http://localhost:8080.

## Set up GitHub

If Git rejects the first push because of the `workflow` scope, run `gh auth refresh -h github.com -s workflow`: the GitHub CLI does not ask for it by default.

After that push, run this once. It needs the [GitHub CLI](https://cli.github.com) and asks before changing anything:

```bash
bash scripts/setup-github.sh     # add a number to require that many approvals
```

From then on, merged pull requests prepare the next release by themselves. [docs/conventions.md](docs/conventions.md) explains titles, versions and documentation. To release, open the release pull request, press "Approve workflows to run", wait for the checks and merge it.

## Before production

- Add authentication if the application is not public.
- Add the origin of your API to `connect-src` in `nginx/headers.conf`.
