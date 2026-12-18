# Correct Examples ✅

## Tech Stack Folder Implications

| Technology | Folder Impact | Example |
|-----------|---------------|---------|
| **shadcn/ui** | `components/ui/` | `npx shadcn add button` → `components/ui/button.tsx` |
| **Zustand** | `store/{domain}.ts` | `store/auth.ts`, `store/cart.ts` (always shared) |
| **Zod** | `lib/validations/` | `lib/validations/product.ts` (shared schemas) |
| **React Hook Form** | Co-located | Usually in forms (feature-specific) |
| **NextAuth** | `lib/actions/auth.ts` | Auth actions (highly shared) |
| **Prisma** | `lib/prisma.ts` | Client singleton in lib |
| **tRPC** | `lib/trpc/` | Server + client setup |
| **React Query** | `lib/query-client.ts` | Client config in lib |

### Installation Commands Impact

```bash
# shadcn creates components/ui/
npx shadcn add button
# → components/ui/button.tsx

# Custom business components go to shared
# → components/shared/product-card.tsx

# Prisma generates to node_modules, access via lib
npx prisma generate
# → Import from lib/prisma.ts (singleton)
```

---

## Component Placement

### Primitive UI Component
```typescript
// Location: components/ui/button.tsx
export function Button({ children, ...props }: ButtonProps) {
  return <button className={cn(...)} {...props}>{children}</button>;
}
```

### Shared Business Component (2+ features)
```typescript
// Location: components/shared/product-card.tsx
export function ProductCard({ product }: ProductCardProps) {
  return <div>{product.name} - ${product.price}</div>;
}
```

### Feature-Specific Component
```typescript
// Location: app/dashboard/_components/stats-card.tsx
export function StatsCard({ stats }: StatsCardProps) {
  // Only used in dashboard
  return <div>{stats.total}</div>;
}
```

## Hook Placement

### Shared Hook (2+ features)
```typescript
// Location: hooks/use-auth.ts
export function useAuth() {
  const [user, setUser] = useState<User | null>(null);
  // Shared authentication logic used everywhere
  return { user, login, logout };
}
```

### Feature-Specific Hook
```typescript
// Location: app/dashboard/hooks.ts
export function useDashboardStats() {
  // Dashboard-specific logic, only used here
  const [stats, setStats] = useState(null);
  return stats;
}
```

## Server Actions

### Co-Located Server Action
```typescript
// Location: app/products/actions.ts
"use server";

import { revalidatePath } from 'next/cache';

export async function createProduct(data: FormData) {
  // Product-specific action
  const product = await db.products.create({
    name: data.get('name') as string,
    price: Number(data.get('price')),
  });
  
  revalidatePath('/products');
  return product;
}
```

### Highly Shared Action (auth)
```typescript
// Location: lib/actions/auth.ts
"use server";

import { redirect } from 'next/navigation';

export async function login(credentials: FormData) {
  // Used in multiple features
  const session = await authenticate(credentials);
  redirect('/dashboard');
}
```

## API Clients

### Base API Client
```typescript
// Location: lib/api/client.ts
const baseURL = process.env.NEXT_PUBLIC_API_URL;

export async function apiClient(endpoint: string, options?: RequestInit) {
  const res = await fetch(`${baseURL}${endpoint}`, {
    ...options,
    headers: {
      'Content-Type': 'application/json',
      ...options?.headers,
    },
  });
  
  if (!res.ok) throw new Error('API Error');
  return res.json();
}
```

### Resource-Specific API Client
```typescript
// Location: lib/api/products.ts
import { apiClient } from './client';
import type { Product } from '@/types/product';

export async function getProducts(): Promise<Product[]> {
  return apiClient('/products');
}

export async function getProduct(id: string): Promise<Product> {
  return apiClient(`/products/${id}`);
}

export async function createProduct(data: CreateProductInput): Promise<Product> {
  return apiClient('/products', {
    method: 'POST',
    body: JSON.stringify(data),
  });
}
```

## Type Placement

### Shared Types (2+ features)
```typescript
// Location: types/product.ts
export interface Product {
  id: string;
  name: string;
  price: number;
  createdAt: Date;
}

export interface CreateProductInput {
  name: string;
  price: number;
}
```

### Feature-Specific Types
```typescript
// Location: app/dashboard/types.ts
export interface DashboardStats {
  totalUsers: number;
  activeToday: number;
  revenue: number;
  // Only used in dashboard feature
}
```

## Import Patterns

### Using Path Aliases
```typescript
// Any file in the project
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { useAuth } from '@/hooks/use-auth';
import { getProducts } from '@/lib/api/products';
import type { Product } from '@/types/product';
```

### Importing Shared Components
```typescript
// Location: app/dashboard/page.tsx
import { ProductCard } from '@/components/shared/product-card';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/hooks/use-auth';
```

## File Naming

### Correct Naming Convention (kebab-case)
```
components/ui/dropdown-menu.tsx
components/shared/product-card.tsx
hooks/use-media-query.ts
lib/format-currency.ts
lib/api/products.ts
app/dashboard/_components/stats-card.tsx
```

## Validation Schemas

### Shared Validation (2+ features)
```typescript
// Location: lib/validations/product.ts
import { z } from 'zod';

export const productSchema = z.object({
  name: z.string().min(3, 'Minimum 3 characters'),
  price: z.number().positive('Must be positive'),
  email: z.email('Invalid email'),
});

export type ProductInput = z.infer<typeof productSchema>;
```

### Feature-Specific Validation
```typescript
// Location: app/dashboard/validations.ts
import { z } from 'zod';

export const dashboardFilterSchema = z.object({
  dateFrom: z.date(),
  dateTo: z.date(),
  // Only used in dashboard
});
```

## Complete Feature Example

### Orders Feature Structure
```
app/(app)/orders/
├── page.tsx
├── actions.ts
├── types.ts
└── _components/
    └── order-card.tsx

# page.tsx
import { Button } from '@/components/ui/button';
import { getOrders } from '@/lib/api/orders';
import { OrderCard } from './_components/order-card';

export default async function OrdersPage() {
  const orders = await getOrders();
  
  return (
    <div>
      <h1>Orders</h1>
      {orders.map(order => (
        <OrderCard key={order.id} order={order} />
      ))}
    </div>
  );
}

# actions.ts
"use server";

import { revalidatePath } from 'next/cache';

export async function createOrder(data: FormData) {
  await db.orders.create({ /* ... */ });
  revalidatePath('/orders');
}

# types.ts
export interface OrderFilters {
  status: 'pending' | 'completed';
  dateFrom: Date;
}
```
