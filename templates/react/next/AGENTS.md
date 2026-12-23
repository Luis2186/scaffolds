# app-template: Next.js site

React rendered by the server with the Next.js App Router. Code is grouped by feature: what changes together lives together.

```text
src/
  app/                  Routes only: each folder is an address, with its page, layout, error and metadata
  features/<feature>/   One feature: its components, server functions, queries and tests
  shared/               What several features use: ui components and lib helpers (site.ts holds the name and address)
  proxy.ts              Runs before each page: sends the Content-Security-Policy with a new nonce
  styles.css            Tailwind and the design tokens (@theme)
e2e/                    Playwright tests, against the production build
```

Read [docs/conventions.md](docs/conventions.md) too.

## Why this structure

The server sends finished HTML, so the page shows at once and search engines read it. Pages stay thin: a file in `src/app` composes components from `src/features`, so routes can move without touching the features.

Every page is rendered on each request, because the nonce of the Content-Security-Policy changes each time and only a page rendered for that request can carry it. That keeps any injected script from running. If a page must be prebuilt for speed, it needs another policy for it: record that decision in `docs/decisions`.

## Add a page

1. Create `src/app/<address>/page.tsx`. It renders components of `src/features/<feature>`, with their tests beside them.
2. Export its `metadata` (title and description): search results show them.
3. Add it to `src/app/sitemap.ts`, and a link in `src/app/layout.tsx` if it belongs in the navigation.
4. Add it to `e2e/pages.spec.ts`, which also checks its accessibility and its security headers.

## Server and client

- Components are Server Components unless they need state, effects or browser events. Then the file starts with `"use client"`, and it stays as small as possible.
- Read data in Server Components with `fetch` or a function of the feature. Use TanStack Query only for data that the browser must refresh or change.
- Change data with Server Functions (`"use server"`), and validate their input with Zod: anyone can call them.
- Never send a secret to the browser: only variables that start with `NEXT_PUBLIC_` reach it.

## Rules

- A feature never imports another feature or `src/app`. When two need the same code, move it to `src/shared`. oxlint checks it (`project/feature-boundaries`, in `lint-rules/`).
- `src/shared` never imports a feature or `src/app`. oxlint checks it.
- Repeat twice before sharing. Move code to `src/shared` when it is truly general, not because it looks similar.
- When the browser calls another origin, add it to `connect-src` in `src/proxy.ts`.

## Skills

| Task | Skill |
|---|---|
| Routes, rendering, caching, the proxy | `nextjs-16` |
| Where each file goes | `nextjs-architecture` (this project uses `src/features` and `src/shared` as described above) |
| Titles, structured data, search engines | `seo-geo` |
| Components, hooks, the React Compiler | `react-19` |
| Types | `typescript` |
| Styles and the theme | `tailwind-4` |
| Data that the browser refreshes or changes | `tanstack-query` |
| Forms and their validation | `react-hook-form`, `zod-4` |
| State shared by distant client components | `zustand-5` |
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
