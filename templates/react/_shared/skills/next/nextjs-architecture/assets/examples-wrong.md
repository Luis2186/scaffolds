# Wrong Examples (Anti-Patterns) ❌

## Cross-Feature Imports

### ❌ WRONG: Importing from another feature
```typescript
// Location: app/dashboard/page.tsx
import { ProductFilters } from '@/app/products/_components/product-filters';
// Never import private components from other features!
```

### ✅ FIX: Extract to shared
```typescript
// 1. Move file: app/products/_components/product-filters.tsx
//    → components/shared/product-filters.tsx

// 2. Update import in app/dashboard/page.tsx
import { ProductFilters } from '@/components/shared/product-filters';
```

## Premature Abstraction

### ❌ WRONG: Moving to shared before needed
```typescript
// Location: components/shared/stats-card.tsx
// Only used in dashboard, but "might be used elsewhere"
export function StatsCard() { }
```

### ✅ FIX: Keep co-located until actually needed
```typescript
// Location: app/dashboard/_components/stats-card.tsx
export function StatsCard() { }

// When ACTUALLY needed in 2nd feature, THEN move to shared
```

## Global Actions Folder

### ❌ WRONG: All actions in /actions folder
```
actions/
├── products.ts
├── users.ts
├── orders.ts
└── settings.ts
```

### ✅ FIX: Co-locate with features
```
app/
├── products/actions.ts
├── users/actions.ts
├── orders/actions.ts
└── settings/actions.ts

# Exception: Highly shared actions
lib/actions/
└── auth.ts  # Used everywhere
```

## Mixing Shared and Private

### ❌ WRONG: Shared component in feature folder
```
app/dashboard/_components/
├── stats-card.tsx        # ✅ Only used in dashboard
└── product-card.tsx      # ❌ Used in 3 features!
```

### ✅ FIX: Separate shared from private
```
app/dashboard/_components/
└── stats-card.tsx        # Dashboard only

components/shared/
└── product-card.tsx      # Used in multiple features
```

## PascalCase Files (Old Convention)

### ❌ WRONG: PascalCase filenames
```
components/ui/Button.tsx
components/ui/DropdownMenu.tsx
hooks/UseMediaQuery.ts
```

### ✅ FIX: Use kebab-case (modern 2026)
```
components/ui/button.tsx
components/ui/dropdown-menu.tsx
hooks/use-media-query.ts
```

## Relative Imports for Shared Code

### ❌ WRONG: Relative imports
```typescript
import { Button } from '../../../components/ui/button';
import { cn } from '../../../../lib/utils';
import { useAuth } from '../../hooks/use-auth';
```

### ✅ FIX: Use path aliases
```typescript
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { useAuth } from '@/hooks/use-auth';
```

## Using src/ Folder (Unnecessary)

### ❌ AVOID: src/ folder (unless many root configs)
```
src/
├── app/
├── components/
├── lib/
└── hooks/
```

### ✅ PREFER: Root structure (Next.js 15 standard)
```
app/
components/
lib/
hooks/
```

## API Calls Scattered in Features

### ❌ WRONG: API logic in feature folders
```typescript
// Location: app/products/api.ts
export async function getProducts() {
  const res = await fetch('/api/products');
  return res.json();
}

// Location: app/dashboard/api.ts
export async function getProducts() {
  // Duplicated! Different implementation!
  const res = await fetch('/api/products');
  return res.json();
}
```

### ✅ FIX: Centralized in lib/api
```typescript
// Location: lib/api/products.ts
export async function getProducts() {
  return apiClient('/products');
}

// Both features import the same function
// app/products/page.tsx
import { getProducts } from '@/lib/api/products';

// app/dashboard/page.tsx
import { getProducts } from '@/lib/api/products';
```

## Shared Hook in Feature Folder

### ❌ WRONG: Auth hook in one feature
```typescript
// Location: app/dashboard/hooks.ts
export function useAuth() {
  // Used in dashboard, products, settings, profile...
  // Should NOT be here!
}
```

### ✅ FIX: Move to shared hooks
```typescript
// Location: hooks/use-auth.ts
export function useAuth() {
  // Now properly shared
}
```

## Feature-Specific Type in Shared Folder

### ❌ WRONG: Dashboard-only type in /types
```typescript
// Location: types/dashboard.ts
export interface DashboardStats {
  totalUsers: number;
  // Only used in dashboard feature!
}
```

### ✅ FIX: Co-locate with feature
```typescript
// Location: app/dashboard/types.ts
export interface DashboardStats {
  totalUsers: number;
}
```

## Fetch Directly in Client Components

### ❌ WRONG: Client-side fetching (use Server Components instead)
```typescript
"use client";

export function ProductList() {
  const [products, setProducts] = useState([]);
  
  useEffect(() => {
    fetch('/api/products')
      .then(r => r.json())
      .then(setProducts);
  }, []);
  
  return <div>{products.map(...)}</div>;
}
```

### ✅ FIX: Use Server Component
```typescript
// No "use client" - Server Component by default
import { getProducts } from '@/lib/api/products';

export async function ProductList() {
  const products = await getProducts();
  
  return <div>{products.map(...)}</div>;
}
```

## Hardcoding URLs and Secrets

### ❌ WRONG: Hardcoded values
```typescript
const API_URL = 'https://api.example.com';
const API_KEY = 'sk_live_123456';  // VERY DANGEROUS!
```

### ✅ FIX: Environment variables
```typescript
// .env.local (NOT committed to git)
NEXT_PUBLIC_API_URL=https://api.example.com
API_KEY=sk_live_123456

// Code
const API_URL = process.env.NEXT_PUBLIC_API_URL!;
const API_KEY = process.env.API_KEY!;  // Server-side only
```

## Barrel Exports Everywhere

### ❌ WRONG: index.ts in every folder (unnecessary complexity)
```
components/ui/
├── button.tsx
├── index.ts        # export * from './button'
├── input.tsx
└── index.ts        # export * from './input'
```

### ✅ PREFER: Direct imports (simpler, better tree-shaking)
```typescript
// Direct import
import { Button } from '@/components/ui/button';

// Not: import { Button } from '@/components/ui';
```

## Console.log in Production

### ❌ WRONG: Debug logs everywhere
```typescript
export function createProduct(data: ProductInput) {
  console.log('Product data:', data);  // Leaks info!
  console.log('User:', user);          // Security risk!
}
```

### ✅ FIX: Conditional logging
```typescript
export function createProduct(data: ProductInput) {
  if (process.env.NODE_ENV === 'development') {
    console.log('Product data:', data);
  }
}
```

## Missing Revalidation After Mutations

### ❌ WRONG: No revalidation after Server Action
```typescript
"use server";

export async function createProduct(data: FormData) {
  await db.products.create({ /* ... */ });
  // Missing revalidation - UI won't update!
}
```

### ✅ FIX: Revalidate after mutation
```typescript
"use server";

import { revalidatePath } from 'next/cache';

export async function createProduct(data: FormData) {
  await db.products.create({ /* ... */ });
  revalidatePath('/products');  // ✅ UI will update
}
```
