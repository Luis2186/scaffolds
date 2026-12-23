# Container and presentational

## Split

| Part | Owns | Never |
|---|---|---|
| Container (`*-page.tsx`, or a hook-using component) | `useQuery`/`useMutation`, route params, navigation, loading and error branches | Markup beyond layout glue |
| Presentational | Props in, JSX out; local UI state only (open/closed) | Fetching, query hooks, router hooks, `fetch` |

## Example

```tsx
// order-list.tsx
import type { Order } from "./order-schema";

interface OrderListProps {
  orders: Order[];
  onSelect: (id: string) => void;
}

export function OrderList({ orders, onSelect }: OrderListProps) {
  return (
    <ul>
      {orders.map((order) => (
        <li key={order.id}>
          <button type="button" onClick={() => { onSelect(order.id); }}>{order.name}</button>
        </li>
      ))}
    </ul>
  );
}
```

```tsx
// orders-page.tsx
export function OrdersPage() {
  const { data, isPending, isError } = useOrders();
  const navigate = useNavigate();
  if (isPending) return <p role="status">Loading</p>;
  if (isError) return <p role="alert">Could not load orders.</p>;
  return <OrderList orders={data} onSelect={(id) => void navigate(`/orders/${id}`)} />;
}
```

## Testing

- Presentational: render with props, assert by role/label/text, click, assert the callback. No network, no router, no `QueryClientProvider`.
- Container: render inside `QueryClientProvider` (and a memory router if it navigates); mock `fetch` with `vi.stubGlobal`; the setup file fails any unmocked request.
- Route wiring: `src/app/router.test.tsx` with `createMemoryRouter(routes, ...)`.
- See `vitest` and `tanstack-query` skills for helpers.

## When not to split

A page that only renders static content is its own presentational component. Do not create a container with no data or navigation.
