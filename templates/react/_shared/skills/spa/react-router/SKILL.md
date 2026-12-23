---
name: react-router
description: "Trigger: route, router.tsx, lazy route, protected route, auth redirect, loader, action, search params, navigation, route error, 404, router test. React Router 8 data mode in the SPA template."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Activation Contract

- Adding or changing a route, layout, redirect, guard, loader/action, search-param state, or route error screen in `src/app/router.tsx`.
- Testing routes or navigation.

Mode is data mode: `createBrowserRouter` + `RouterProvider`. Never apply framework-mode patterns (`routes.ts`, `@react-router/dev`, `Route.*` generated types, `react-router.config.ts`) or declarative `<BrowserRouter>/<Routes>` patterns unless migrating on request. The installed `react-router` docs in `node_modules/react-router/docs/` are the truth; check a doc's `[MODES: ...]` marker.

## Hard Rules

- Import everything from `react-router`, except `RouterProvider`, which comes from `react-router/dom`. `react-router-dom` does not exist in v8.
- Define routes as one `routes` array of objects (`Component`, `ErrorBoundary`, `lazy`), exported for tests; `createBrowserRouter(routes)` is called once, outside React.
- Every page route uses `lazy` with a dynamic import of the feature's page. Layouts and the error boundary stay eager.
- Keep the root `ErrorBoundary` (`route-error.tsx`) and the `path: "*"` not-found route. Never render `error.stack` or messages to people; report or log them.
- Guards are loader/middleware redirects on one layout route that wraps protected children, never a check inside each page. Guards are UX only: the API enforces authorization (`frontend-security`).
- Read the post-login `next` target through `safeReturnPath` (`frontend-security`): keep it only when it resolves to the app's own origin; otherwise go to `/`.
- Server data goes through TanStack Query hooks, not loader data copied into state (`tanstack-query`). A loader may prefetch with `queryClient.ensureQueryData`.
- Filter, sort, and page state lives in search params (`useSearchParams`), parsed with a Zod schema, never mirrored into `useState`.
- After each navigation, move focus to the page `<h1>` (or the `main` landmark with `tabIndex={-1}`) and keep the title updated; React Router does not do this (`accessibility`).
- Use `<Link>`/`<NavLink>` for navigation and `<Form>` for mutations that navigate; never `<a onClick>` or `window.location`.
- Follow template rules: explicit types, no call as an argument of another call, no `useMemo`/`useCallback`.

## Decision Gates

| Need | Action |
|---|---|
| New page | Feature page file + `lazy` route child of `RootLayout` (`react-architecture`) |
| Pages that need a session | Child of a `RequireAuth` layout route; see `references/protected-routes.md` |
| Data before render | `loader` that calls `ensureQueryData`; otherwise fetch in the page with `useQuery` |
| Mutation then redirect | `action` + `<Form>`, or `useMutation` then `navigate` |
| Slow lazy chunk | `useNavigation().state` for a global pending bar; per-route `HydrateFallback` only for first load |
| Shareable UI state | Search params, not store state |
| Typed params/search | Zod-parse `useParams`/`useSearchParams`; do not switch routers for typing |

## Execution Steps

1. Detect mode from code (`createBrowserRouter` + `RouterProvider`); read the installed docs for the exact API.
2. Add or edit the route object in `routes`; lazy-import the page.
3. Add nav link in `root-layout.tsx` (`NavLink`, `aria-label` kept).
4. Add a router test with `createMemoryRouter(routes, { initialEntries })`; cover the redirect or error case you added.
5. Add the path to `e2e/pages.spec.ts`.
6. Run `pnpm lint`, `pnpm typecheck`, `pnpm test`.

## Output Contract

- The route object added or changed, and which layout it sits under.
- Guard and redirect behavior stated (who is redirected where), if any.
- Tests added and result of lint, typecheck, test.

## References

- [references/data-mode.md](references/data-mode.md)
- [references/protected-routes.md](references/protected-routes.md)
- [references/testing-routes.md](references/testing-routes.md)
