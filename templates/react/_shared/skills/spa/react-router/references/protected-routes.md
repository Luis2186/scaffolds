# Protected routes

Client-side guards decide what the UI shows. The .NET API must still reject unauthenticated or unauthorized calls (`frontend-security`). Never put secrets or permission checks only in the client.

## Pattern: one guard layout route

```tsx
// src/app/require-auth.ts
import { redirect } from "react-router";
import { queryClient } from "../shared/lib/query-client";
import { sessionQuery } from "../features/auth/session-query"; // composed in app/, not shared/

export async function requireAuth({ request }: { request: Request }) {
  const session = await queryClient.ensureQueryData(sessionQuery);
  if (session === null) {
    const url = new URL(request.url);
    const next = encodeURIComponent(url.pathname + url.search);
    throw redirect(`/login?next=${next}`);
  }
  return session;
}
```

```tsx
{
  path: "/",
  Component: RootLayout,
  ErrorBoundary: RouteError,
  children: [
    { path: "login", lazy: async () => ({ Component: (await import("../features/auth/login-page")).LoginPage }) },
    {
      loader: requireAuth,
      Component: Outlet,
      children: [
        { path: "orders", lazy: async () => ({ Component: (await import("../features/orders/orders-page")).OrdersPage }) },
      ],
    },
    { path: "*", lazy: async () => ({ Component: (await import("../features/not-found/not-found-page")).NotFoundPage }) },
  ],
}
```

The guard lives in `src/app/` because it composes a feature: a feature must not import `src/app`, and `src/shared` must not import a feature.

## Rules

- The loader runs before the child renders, so protected pages never flash.
- After login, `redirect(safeNext)` where `safeNext` passes `next.startsWith("/") && !next.startsWith("//") && !next.includes("\\")`, else `/`. Browsers read `/\evil.example` as `//evil.example`, so a backslash anywhere is refused (`frontend-security`).
- On logout: clear the session query (`queryClient.removeQueries`/`clear`) and `navigate("/login")`.
- A 401 from any API call: clear the session and redirect to login once, from the HTTP client or `QueryCache` `onError`.
- Role-based UI: hide links by role from the session data; the route still needs an API-enforced check.
- Middleware is an alternative (`middleware: [fn]` on the same layout route); a `loader` is simplest and runs on every navigation to the children.
