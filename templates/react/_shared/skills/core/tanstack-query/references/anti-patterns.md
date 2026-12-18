# TanStack Query v5 — Anti-Patterns

## 1. Mirroring server data into a client store

```ts
// WRONG — duplicates server state, causes stale/inconsistent data
const { data: todos } = useQuery(todosQuery())
useEffect(() => {
  if (todos) useTodoStore.setState({ todos }) // syncing into Zustand
}, [todos])

// CORRECT — read directly from the query
const { data: todos } = useQuery(todosQuery())
// use `todos` in JSX directly; no need for a client store
```

TanStack Query IS the cache. Zustand is for UI-only state that has no server representation.

---

## 2. Non-array or unstable query keys

```ts
// WRONG — string key, impossible to scope invalidations
useQuery({ queryKey: 'todos', queryFn: fetchTodos })

// WRONG — object created inline on every render (new reference = new key)
useQuery({ queryKey: { entity: 'todos', id }, queryFn: ... })

// CORRECT — stable array, use a factory
useQuery({ queryKey: todoKeys.detail(id), queryFn: () => fetchTodo(id) })
```

---

## 3. Not invalidating after mutations

```ts
// WRONG — cache is stale after mutation; UI shows old data
useMutation({
  mutationFn: createTodo,
  // missing onSettled / invalidateQueries
})

// CORRECT
useMutation({
  mutationFn: createTodo,
  onSettled: () => qc.invalidateQueries({ queryKey: todoKeys.lists() }),
})
```

Prefer `onSettled` over `onSuccess` — it fires even when the mutation errors, preventing permanently stale cache.

---

## 4. useEffect + fetch instead of useQuery

```ts
// WRONG — manual fetch loses caching, deduplication, background refetch, devtools
useEffect(() => {
  fetch('/api/todos').then(r => r.json()).then(setTodos)
}, [])

// CORRECT
const { data: todos } = useQuery(todosQuery())
```

If you find yourself writing `useEffect` + `fetch` + `useState` for server data, that is always a `useQuery`.

---

## 5. Global staleTime: Infinity without justification

```ts
// RISKY — data never refetches; suitable only for truly static data (e.g. config)
const queryClient = new QueryClient({
  defaultOptions: { queries: { staleTime: Infinity } },
})

// CORRECT — set conservatively at the query level when the data is known static
queryOptions({ queryKey: ['config'], queryFn: fetchConfig, staleTime: Infinity })
```

Setting `staleTime: Infinity` globally silently breaks background synchronization for all queries.

---

## 6. Creating QueryClient inside a client component

```tsx
// WRONG — new client (empty cache) on every render
function App() {
  const qc = new QueryClient() // recreated every render!
  return <QueryClientProvider client={qc}>...</QueryClientProvider>
}

// CORRECT — use getQueryClient() which returns the browser singleton
// (and a fresh instance per request on the server — see patterns.md → QueryClient Setup)
import { getQueryClient } from '@/lib/query-client'
const [queryClient] = useState(() => getQueryClient())
function App() {
  return <QueryClientProvider client={queryClient}>...</QueryClientProvider>
}
```

> **Server Components are the exception:** Inside a Server Component, `new QueryClient()` per
> render (or `getQueryClient()` which does the same on the server) is CORRECT — it creates a
> fresh, request-scoped instance. The anti-pattern above applies only to client components.

---

## 7. Using string query keys for invalidation scope

```ts
// WRONG — invalidates nothing useful; string keys don't compose
qc.invalidateQueries({ queryKey: 'todos' })

// CORRECT — invalidates all queries under the 'todos' namespace
qc.invalidateQueries({ queryKey: todoKeys.all() })
```

---

## 8. Skipping HydrationBoundary in Next.js 16

```tsx
// WRONG — prefetch on server, but no hydration → client refetches on mount (double fetch)
export default async function Page() {
  const qc = getQueryClient()
  await qc.prefetchQuery(todosQuery())
  return <TodoList /> // cache is lost; client starts empty
}

// CORRECT
export default async function Page() {
  const qc = getQueryClient()
  await qc.prefetchQuery(todosQuery())
  return (
    <HydrationBoundary state={dehydrate(qc)}>
      <TodoList />
    </HydrationBoundary>
  )
}
```

---

## 9. `onSuccess`/`onError`/`onSettled` on `useQuery` — removed in v5

```ts
// WRONG — these callbacks do not exist on useQuery in v5; they were removed
useQuery({
  queryKey: todoKeys.list(filters),
  queryFn: fetchTodos,
  onSuccess: (data) => toast.success('Loaded!'),  // ❌ removed in v5
  onError: (err) => toast.error(err.message),      // ❌ removed in v5
})

// CORRECT option A — derive in render / useEffect
const { data, error } = useQuery(todosQuery(filters))
useEffect(() => {
  if (error) toast.error(error.message)
}, [error])

// CORRECT option B — global QueryCache handler (one place for all query errors)
const queryClient = new QueryClient({
  queryCache: new QueryCache({
    onError: (error) => toast.error(error.message),
  }),
})
```

`onSuccess`/`onError`/`onSettled` remain valid on `useMutation` — they were only removed from `useQuery`.
