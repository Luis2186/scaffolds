# Data mode reference (React Router 8)

Template pins `react-router` 8.5.4. v8 needs Node 22.22+, React 19.2.7+, Vite 7+, ESM-only. `react-router-dom` is removed. The `future.v8_*` flags are now default behavior; remove them if found.

## Imports

```tsx
import { createBrowserRouter, Link, Outlet, redirect } from "react-router";
import { RouterProvider } from "react-router/dom";
```

`react-router/dom`'s `RouterProvider` wires `ReactDOM.flushSync` (needed by `flushSync` and view transitions); the docs say to use it unless running in a non-DOM environment.

## Route object

```tsx
{
  path: "orders/:orderId",
  lazy: async () => ({ Component: (await import("../features/orders/order-page")).OrderPage }),
}
```

`lazy` may also be an object of per-property loaders (`lazy: { loader: ..., Component: ... }`) to load the component and loader separately.

## Pieces

| Piece | Use |
|---|---|
| `ErrorBoundary` | Component without props; read `useRouteError()` + `isRouteErrorResponse` |
| `loader` / `action` | Run before render / on `<Form>` submit; throw `redirect("/x")` or a `Response` |
| `middleware` | `[fn]`; runs on navigation, `throw redirect(...)`, shares values via `context` (`createContext`, `getContext` on the router) |
| `shouldRevalidate` | `() => false` to skip a route's loader after actions/param changes |
| `useNavigation()` | `idle` / `loading` / `submitting` for a global pending indicator |
| `ScrollRestoration` | Render once in the layout |
| `useSearchParams` | URL state; Zod-parse |

## Errors

- A throw in a loader, action, or render is caught by the nearest `ErrorBoundary`; the root one is `route-error.tsx`.
- `throw new Response("Not found", { status: 404 })` from a loader renders as a route error response.
- Unknown URLs: keep the `path: "*"` route.

## Out of scope

Framework mode, RSC (unstable, opt-in), and declarative mode. Do not introduce them. TanStack Router is not adopted here; do not switch to get typed search params.
