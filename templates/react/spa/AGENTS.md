# app-template: single page application

React in the browser, built by Vite. Code is grouped by feature: what changes together lives together.

```text
src/
  app/                  The shell: providers, router, layout, and the page shown when one fails
  features/<feature>/   One feature: its pages, components, hooks, queries and tests
  shared/               What several features use: ui components and lib helpers
  styles.css            Tailwind and the design tokens (@theme)
e2e/                    Playwright tests, against the production build
nginx/                  How the container serves the build, with its security headers
```

Read [docs/conventions.md](docs/conventions.md) too.

## Why this structure

Adding or changing a feature touches one folder. A screen does not need search engines or a server, so the whole application is static files that any web server can deliver. The price: the first visit downloads the JavaScript before showing anything. For public pages that must load fast and appear in search results, use the Next.js template.

## Add a page

1. Create `src/features/<feature>/<name>-page.tsx`, with the page and its test beside it.
2. Add its route to `src/app/router.tsx`, with `lazy`, so that its code loads on the first visit.
3. Put a link to it in `src/app/root-layout.tsx` if it belongs in the navigation.
4. Add it to `e2e/pages.spec.ts`, which also checks its accessibility.

## Call an API

1. Copy the OpenAPI document of the API to `openapi/v1.json` with a command (`cp`, `curl`) and run `pnpm generate:api`: it writes one function for each endpoint in `src/shared/api/generated`, and each one parses its answer with Zod (`api-contract`). Commit both. Write a schema by hand, in the feature, only for an API without that document.
2. Read with `useQuery` and change with `useMutation`, in a hook of the feature (`use-<thing>.ts`). Build the query keys of the feature in one object. When the API refuses a request, the function throws: `problemOf(error)` (`src/shared/api/problem.ts`) gives its status and code.
3. In development, add a `server.proxy` in `vite.config.ts`, so that the browser calls the same origin.
4. In production, if the API has another origin, set it in `output.baseUrl` of `orval.config.ts`, because the client calls relative addresses, and add it to `connect-src` in `nginx/headers.conf`.

## Rules

- A feature never imports another feature or `src/app`. When two need the same code, move it to `src/shared`. oxlint checks it (`project/feature-boundaries`, in `lint-rules/`).
- `src/shared` never imports a feature or `src/app`. oxlint checks it.
- Repeat twice before sharing. Move code to `src/shared` when it is truly general, not because it looks similar.
- Environment variables start with `VITE_`, are public in the browser, and never hold a secret.

## Skills

| Task | Skill |
|---|---|
| Where each file goes, containers and presentational components | `react-architecture` (this project uses `src/features` and `src/shared` as described above) |
| Routes, loaders, lazy and protected routes | `react-router` |
| Components, hooks, the React Compiler | `react-19` |
| Types | `typescript` |
| Styles and the theme | `tailwind-4` |
| Server data, caching, mutations | `tanstack-query` |
| Forms and their validation | `react-hook-form`, `zod-4` |
| State shared by distant components | `zustand-5` |
| Dates and time zones | `temporal` |
| Component and unit tests | `vitest` |
| End-to-end tests | `playwright` |
| Visual design and usability | `frontend-design`, `ui-ux-design-pro` |
| Keyboard, screen readers, contrast | `accessibility` |
| XSS, the CSP, tokens and the session | `frontend-security` |
| Error reporting and Web Vitals | `frontend-observability` |
| The API client generated from the OpenAPI document | `api-contract` |
| Dependencies and their security | `pnpm-security` |
| Dockerfile | `docker` |
| CI workflows | `github-actions` |

## When to move on

Several applications share components or rules: move to a pnpm workspace with a shared `ui` package.
