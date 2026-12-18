# app-template

Read [AGENTS.md](AGENTS.md) for the structure and how to add a page.

## Run it

Needs [pnpm](https://pnpm.io/installation) 10 or later. pnpm downloads the Node.js version of `package.json` by itself.

```bash
pnpm install
pnpm dev
```

The site opens at http://localhost:3000.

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
docker build --build-arg NEXT_PUBLIC_SITE_URL=http://localhost:3000 -t app-template .
docker run --rm -p 3000:3000 app-template
```

It opens at http://localhost:3000. `/api/health` answers while the server is alive.

## Set up GitHub

If Git rejects the first push because of the `workflow` scope, run `gh auth refresh -h github.com -s workflow`: the GitHub CLI does not ask for it by default.

After that push, run this once. It needs the [GitHub CLI](https://cli.github.com) and asks before changing anything:

```bash
bash scripts/setup-github.sh     # add a number to require that many approvals
```

From then on, merged pull requests prepare the next release by themselves. [docs/conventions.md](docs/conventions.md) explains titles, versions and documentation. To release, open the release pull request, press "Approve workflows to run", wait for the checks and merge it.

## Before production

- Build with `NEXT_PUBLIC_SITE_URL` set to the public address: the sitemap and shared links use it.
- Set the name and description of the site in `src/shared/lib/site.ts`.
- Add the origin of your API to `connect-src` in `src/proxy.ts` if the browser calls it.
