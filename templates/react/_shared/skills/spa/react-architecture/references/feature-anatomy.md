# Feature anatomy

A feature grows only as needed. Start with one file, add folders when a second file of that kind appears.

```text
src/features/orders/
  orders-page.tsx          container: reads data, handles navigation
  orders-page.test.tsx
  order-list.tsx           presentational: props -> JSX
  order-list.test.tsx
  use-orders.ts            useQuery/useMutation, query keys object
  order-schema.ts          Zod schema + z.infer type, only for data the generated client does not describe
```

Add `components/`, `hooks/`, or `api/` only when the flat list stops being readable. Never add an empty folder or a placeholder.

## Files

| File | Holds |
|---|---|
| `<name>-page.tsx` | Route target; exported as a named export (router imports it lazily) |
| `use-<thing>.ts` | Query/mutation hook; one `ordersKeys` object per feature |
| `<thing>-schema.ts` | Hand-written Zod schema, only where the generated client (`api-contract`) has none; every API response is parsed |
| `<thing>.tsx` | Presentational component |

## Wiring

- Route: `lazy: async () => ({ Component: (await import("../features/orders/orders-page")).OrdersPage })` in `src/app/router.tsx`.
- Nav link in `src/app/root-layout.tsx`; e2e entry in `e2e/pages.spec.ts` (axe included).
- API origin: dev `server.proxy`; production `connect-src` in `nginx/headers.conf`.

## Barrels

The template has no `index.ts` barrels. A barrel that re-exports a page with its siblings makes a lazy import pull the whole feature into one chunk and hides import cycles. Import the defining file instead. (The boundary rule checks `export ... from` too.)

## What `project/feature-boundaries` checks

A feature importing another feature or `src/app`, and `src/shared` importing a feature or `src/app`, fail the lint. `app` composes features; features do not know `app`.
