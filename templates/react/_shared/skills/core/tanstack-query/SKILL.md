---
name: tanstack-query
description: "Trigger: TanStack Query, React Query, useQuery, useMutation, query key, server state, caching, invalidation, optimistic update, staleTime. Server-state management with TanStack Query v5."
license: MIT
metadata:
  author: community-adapted
  version: "1.0"
---

## Activation Contract

Activate when the task involves:
- Fetching, caching, or synchronizing data from an API or server
- `useQuery`, `useMutation`, `useInfiniteQuery`, `prefetchQuery`, `HydrationBoundary`
- Query key design, invalidation strategy, or optimistic updates
- Next.js 16 server prefetch + client hydration with RSC

Do NOT activate for client-only UI state (filters, modals, form step) — that belongs to `zustand-5`.

**State boundary (non-negotiable):**
- TanStack Query owns SERVER state (remote data, async fetches, cache).
- Zustand owns CLIENT/UI state (local interactions, ephemeral view state).
- NEVER mirror fetched server data into a Zustand store — that is the primary anti-pattern.

## Hard Rules

1. **v5 object signature only** — `useQuery({ queryKey, queryFn })`, never positional args.
2. **Query keys are arrays** — hierarchical `[entity, id?, filters?]`, all parts JSON-serializable.
3. **Use query key factories** for any non-trivial app — co-locate with the feature, export as `const todoKeys = { all: ['todos'], list: (f) => ['todos', 'list', f] }`.
4. **Co-locate typed configs with `queryOptions()`** — share between `useQuery` and `prefetchQuery`.
5. **ONE `QueryClient` instance on the browser** — create as a module-level singleton at app root; never recreate per render.
   On the **server** (Next.js Server Components / SSR), create a **new `QueryClient` per request** — a server singleton leaks cache data between concurrent users. Use the official `getQueryClient()` pattern with `isServer` check (see `references/patterns.md` → QueryClient Setup).
   Recommended defaults: `staleTime: 60_000`, `gcTime: 300_000`, `retry: 1`, `refetchOnWindowFocus: false`.
6. **Mutations MUST invalidate** — call `queryClient.invalidateQueries({ queryKey: ... })` in `onSettled` (not `onSuccess`; runs even on error).
7. **Optimistic updates require rollback** — implement `onMutate` (snapshot + cancel) / `onError` (rollback) / `onSettled` (invalidate).
8. **`onSuccess`/`onError`/`onSettled` do NOT exist on `useQuery`** — these callbacks were **removed from `useQuery` in v5**. They remain only on `useMutation`. For side effects on query results, use a `useEffect` that watches `data`/`error`, or register global handlers via `QueryCache` (see `references/patterns.md` → Error Normalization).
9. **`suspense: true` on `useQuery` was REMOVED in v5** — the option no longer exists. Use the
   dedicated **`useSuspenseQuery`** hook instead. It guarantees `data` is always defined (never
   `undefined`) and integrates with `<Suspense>` and error boundaries automatically.
   ```typescript
   // ❌ v4 pattern — broken silently in v5
   const { data } = useQuery({ queryKey, queryFn, suspense: true })

   // ✅ v5
   import { useSuspenseQuery } from '@tanstack/react-query'
   const { data } = useSuspenseQuery({ queryKey, queryFn })
   ```
   > Ref: [TanStack Query v5 migration guide](https://tanstack.com/query/latest/docs/framework/react/guides/migrating-to-v5)
10. **`isPending` is the v5 initial-load gate** — `isLoading` in v5 means `isPending && isFetching`; it returns `false` for a disabled query with no data. Always use `isPending` to gate the skeleton/loading UI. Never reach for the v4 `isLoading` semantic.
11. **Devtools in dev only** — `import { ReactQueryDevtools } from '@tanstack/react-query-devtools'` behind `process.env.NODE_ENV === 'development'`.
12. **Next.js 16: prefetch on the server, hydrate on the client** — use `prefetchQuery` in Server Components + `<HydrationBoundary>` in the client tree. Never fetch the same data twice.
13. **Normalize errors** — wrap `queryFn` errors into a typed `AppError`; surface via a central error handler (toast/boundary), not ad-hoc per component.

## Decision Gates

| Situation | Action |
|-----------|--------|
| Data comes from an API/server | `useQuery` + query key factory |
| Write that must refresh cache | `useMutation` + `invalidateQueries` in `onSettled` |
| Immediate UI feedback before server responds | Optimistic update pattern |
| List with "load more" / cursor pagination | `useInfiniteQuery` with cursor in query key |
| Same query needed on initial SSR + client | `prefetchQuery` + `HydrationBoundary` |
| Sharing query config between server and client | `queryOptions()` |
| UI-only state (open/closed, selected tab) | Zustand (`zustand-5` skill) — not TanStack Query |

## Execution Steps

1. Define query key factory for the feature (`references/patterns.md` → Query Key Factory).
2. Create typed config with `queryOptions()`.
3. In Server Components (Next.js): `await queryClient.prefetchQuery(options)`.
4. Wrap client subtree with `<HydrationBoundary state={dehydrate(queryClient)}>`.
5. In client components: `useQuery(options)` — data is already warm from prefetch.
6. For mutations: implement `onMutate` / `onError` / `onSettled`; invalidate in `onSettled`.
7. For optimistic updates: snapshot in `onMutate`, rollback in `onError`, always invalidate in `onSettled`.
8. Add `<ReactQueryDevtools />` in root layout, dev-only.

## Output Contract

- `QueryClient` is a module-level singleton on the browser; created fresh per request on the server (never a server-side singleton — that leaks data between users).
- All query keys are arrays; no raw strings.
- Every mutation has an `onSettled` that invalidates.
- Optimistic updates include rollback context.
- Server-fetched data is not duplicated into any client store.
- Devtools conditionally imported (dev only).

## References

- [`references/patterns.md`](references/patterns.md) — QueryClient setup, key factory, useQuery, useMutation, optimistic update, infinite query, Next.js prefetch/hydration, error normalization.
- [`references/anti-patterns.md`](references/anti-patterns.md) — Common mistakes with explanations and correct alternatives.
- Cross-skill: `zustand-5` (client/UI state), `nextjs-16` (App Router, Server Components, RSC hydration), `react-19` (Suspense, transitions).
