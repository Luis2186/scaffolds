---
name: react-architecture
description: "Trigger: new feature, where does this file go, move to shared, container vs presentational, cross-feature import, feature-boundaries lint error, test placement. Feature-based React SPA structure."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Activation Contract

- Adding a feature, page, hook, query, or component to the SPA template (`src/app`, `src/features`, `src/shared`).
- Deciding where code lives, whether to move it to `src/shared`, or fixing a `project/feature-boundaries` error.
- Splitting a component into container and presentational parts; deciding where its test goes.

`AGENTS.md` holds the folder map; this skill holds the how. If they differ, `AGENTS.md` wins.

## Hard Rules

- Imports flow one way: `shared` -> `features` -> `app`. A feature never imports another feature; `src/shared` never imports `src/features` or `src/app`. `project/feature-boundaries` fails the build; never disable it.
- New code starts inside its feature. A feature never imports another feature, so when a second feature needs the code, copy it (`AGENTS.md`: repeat twice before sharing); on the third copy, move it to `src/shared`. Only code that is truly general (generic UI, a helper that names no feature) may move on the second use.
- `src/shared` holds no domain logic: no feature names, no business rules, no feature query keys.
- Create only the subfolders a feature needs now (`components/`, `hooks/`, `api/`). No empty folders, no placeholder files.
- No barrel `index.ts` files. Import the file that defines the symbol, so lazy routes keep their own chunk and cycles stay visible.
- A container owns data (`use-*` hooks, queries, mutations, navigation). A presentational component takes props and returns JSX: no fetching, no router hooks, no query hooks.
- Only `app/` wires things: providers, router, layout. A feature exports pages and hooks; `app/router.tsx` imports its page lazily.
- One HTTP entry point: a single module in `src/shared/lib` builds requests; features never call `fetch` on their own.
- Tests sit beside the code (`name.test.tsx`); e2e specs live in `e2e/`. Follow `vitest`, `playwright`, and `tanstack-query` skills for how.
- Follow template rules: explicit types, no call as an argument of another call, no `useMemo`/`useCallback`, pnpm, oxlint (`react-19`, `typescript` skills).

## Decision Gates

| Situation | Action |
|---|---|
| Two features need the same code | Copy it, or move it to `src/shared` now if it is truly general; on the third copy move it |
| Code is generic UI or a helper with no feature words | `src/shared/ui` or `src/shared/lib` |
| Code needs a feature type or rule | Keep it in the feature, even if two use it; pass data via props or `app/` |
| Component fetches and renders | Split: `<name>-page.tsx` (container) + presentational component |
| Presentational piece used by one page only | Keep beside the page; do not create `components/` for one file |
| Feature needs another feature's data | Compose both in a container under `app/`, or lift the shared type to `shared` |

## Execution Steps

1. Pick the feature folder `src/features/<feature>/`; create only needed files.
2. Write the page (container) `<name>-page.tsx` and its hook `use-<thing>.ts`; keep the query keys in the feature, and parse responses with the generated client's schema (`api-contract`); hand-write a Zod schema only where none is generated.
3. Extract presentational components that take props; add their tests beside them.
4. Register the route in `src/app/router.tsx` with `lazy` (see `react-router`) and the nav link in `root-layout.tsx`.
5. Add the page to `e2e/pages.spec.ts`.
6. Run `pnpm lint`, `pnpm typecheck`, `pnpm test`.

## Output Contract

- Files created/changed, each with its layer (`app`, `feature`, `shared`) and one reason.
- Confirmation that no import crosses a boundary and no empty folder or barrel was added.
- Result of lint, typecheck and test.

## References

- [references/feature-anatomy.md](references/feature-anatomy.md)
- [references/container-presentational.md](references/container-presentational.md)
- [references/moving-to-shared.md](references/moving-to-shared.md)
