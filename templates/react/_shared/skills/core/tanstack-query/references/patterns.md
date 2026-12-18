# TanStack Query v5 — Patterns

## QueryClient Setup

> **Browser vs Server rule:** On the browser, use a module-level singleton — one instance for the
> entire app lifetime. On the server (Next.js Server Components / SSR), you MUST create a new
> `QueryClient` per request. A server-side singleton leaks cache data between concurrent users.
> Use the `getQueryClient()` helper below which enforces this boundary automatically.

```tsx
// lib/query-client.ts
import { QueryClient, isServer } from '@tanstack/react-query'

function makeQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 60_000,        // 1 min — data is fresh, no background refetch
        gcTime: 300_000,          // 5 min — cache retained after unmount
        retry: 1,
        refetchOnWindowFocus: false,
      },
    },
  })
}

// Browser: reuse the singleton across the app lifetime.
// Server: always create a new instance so concurrent requests are isolated.
let browserQueryClient: QueryClient | undefined = undefined

export function getQueryClient() {
  if (isServer) {
    // Server — always a fresh client (no singleton — prevents data leaks between requests)
    return makeQueryClient()
  }
  if (!browserQueryClient) browserQueryClient = makeQueryClient()
  return browserQueryClient
}
```

```tsx
// app/providers.tsx (client component)
'use client'
import { useState } from 'react'
import { QueryClientProvider } from '@tanstack/react-query'
import { ReactQueryDevtools } from '@tanstack/react-query-devtools'
import { getQueryClient } from '@/lib/query-client'

export function Providers({ children }: { children: React.ReactNode }) {
  // useState ensures the client is only created once per component mount on the browser
  const [queryClient] = useState(() => getQueryClient())
  return (
    <QueryClientProvider client={queryClient}>
      {children}
      {process.env.NODE_ENV === 'development' && <ReactQueryDevtools />}
    </QueryClientProvider>
  )
}
```

---

## Query Key Factory

```ts
// features/todos/query-keys.ts
export const todoKeys = {
  all:    ()           => ['todos']                    as const,
  lists:  ()           => ['todos', 'list']            as const,
  list:   (f: Filters) => ['todos', 'list', f]         as const,
  detail: (id: string) => ['todos', 'detail', id]      as const,
}
```

---

## queryOptions (shared between server and client)

```ts
// features/todos/queries.ts
import { queryOptions } from '@tanstack/react-query'
import { todoKeys } from './query-keys'

export const todosQuery = (filters: Filters) =>
  queryOptions({
    queryKey: todoKeys.list(filters),
    queryFn:  () => fetchTodos(filters),
    staleTime: 30_000,
  })

export const todoDetailQuery = (id: string) =>
  queryOptions({
    queryKey: todoKeys.detail(id),
    queryFn:  () => fetchTodo(id),
  })
```

---

## useQuery

```tsx
// features/todos/TodoList.tsx
'use client'
import { useQuery } from '@tanstack/react-query'
import { todosQuery } from './queries'

export function TodoList({ filters }: { filters: Filters }) {
  const { data, isPending, isError, error } = useQuery(todosQuery(filters))

  if (isPending) return <Skeleton />
  if (isError)   return <ErrorMessage error={error} />
  return <ul>{data.map(t => <TodoItem key={t.id} todo={t} />)}</ul>
}
```

---

## useMutation with Invalidation

```ts
// features/todos/mutations.ts
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { todoKeys } from './query-keys'

export function useCreateTodo() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (input: CreateTodoInput) => createTodo(input),
    onSettled: () => {
      // onSettled runs on success AND error — always invalidate
      qc.invalidateQueries({ queryKey: todoKeys.lists() })
    },
  })
}
```

---

## Optimistic Update with Rollback

```ts
export function useUpdateTodo() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: Partial<Todo> }) =>
      updateTodo(id, data),

    onMutate: async ({ id, data }) => {
      // 1. Cancel in-flight queries to avoid overwriting optimistic update
      await qc.cancelQueries({ queryKey: todoKeys.detail(id) })
      // 2. Snapshot previous value for rollback
      const previous = qc.getQueryData(todoKeys.detail(id))
      // 3. Apply optimistic update
      qc.setQueryData(todoKeys.detail(id), (old: Todo) => ({ ...old, ...data }))
      return { previous }
    },

    onError: (_err, { id }, ctx) => {
      // Rollback to snapshot
      if (ctx?.previous) qc.setQueryData(todoKeys.detail(id), ctx.previous)
    },

    onSettled: (_data, _err, { id }) => {
      // Always reconcile with server
      qc.invalidateQueries({ queryKey: todoKeys.detail(id) })
    },
  })
}
```

---

## Paginated / Infinite Query

```ts
import { useInfiniteQuery } from '@tanstack/react-query'

export function useTodosInfinite(filters: Filters) {
  return useInfiniteQuery({
    queryKey:        todoKeys.list(filters),
    queryFn:         ({ pageParam }) => fetchTodos({ ...filters, cursor: pageParam }),
    initialPageParam: null as string | null,
    getNextPageParam: (lastPage) => lastPage.nextCursor ?? null,
  })
}
```

---

## Next.js 16 — Server Prefetch + HydrationBoundary

```tsx
// app/todos/page.tsx (Server Component)
import { dehydrate, HydrationBoundary } from '@tanstack/react-query'
import { getQueryClient } from '@/lib/query-client'
import { todosQuery } from '@/features/todos/queries'
import { TodoList } from '@/features/todos/TodoList'

export default async function TodosPage() {
  // getQueryClient() returns a fresh QueryClient on the server (never a singleton — prevents
  // data leaks between concurrent requests). On the browser this returns the stable singleton.
  const qc = getQueryClient()
  await qc.prefetchQuery(todosQuery({ status: 'open' }))

  return (
    // Serializes the prefetched cache into the HTML stream
    <HydrationBoundary state={dehydrate(qc)}>
      <TodoList filters={{ status: 'open' }} />
    </HydrationBoundary>
  )
}
```

The client `useQuery` call inside `TodoList` finds data already in cache — **no double fetch**.

---

## Error Normalization

```ts
// lib/query-errors.ts
export class AppError extends Error {
  constructor(public status: number, message: string) {
    super(message)
  }
}

// In queryFn
async function fetchTodos(filters: Filters): Promise<Todo[]> {
  const res = await fetch(`/api/todos?${toParams(filters)}`)
  if (!res.ok) throw new AppError(res.status, await res.text())
  return res.json()
}
```

```tsx
// Global error handler via QueryCache
const queryClient = new QueryClient({
  queryCache: new QueryCache({
    onError: (error) => {
      if (error instanceof AppError) toast.error(error.message)
    },
  }),
})
```
