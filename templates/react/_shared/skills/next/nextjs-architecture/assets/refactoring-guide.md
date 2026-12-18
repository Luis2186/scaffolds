# Refactoring Guide: Specific → Shared

## When to Refactor

```
✅ Component/hook/util used in 2+ features → Move to shared
❌ "Might be used elsewhere" → DON'T MOVE (YAGNI principle)
```

## Step-by-Step Process

### Example: Moving a Component

#### Initial State (Used in 1 feature)
```
app/products/_components/product-card.tsx  # Only used in products
```

```typescript
// app/products/page.tsx
import { ProductCard } from './_components/product-card';
```

#### Trigger: Now needed in dashboard
```
Dashboard needs to show products → ProductCard needed in 2 places
```

#### Refactoring Steps

**1. Move the file**
```bash
mv app/products/_components/product-card.tsx \
   components/shared/product-card.tsx
```

**2. Update imports in products feature**
```typescript
// app/products/page.tsx
- import { ProductCard } from './_components/product-card';
+ import { ProductCard } from '@/components/shared/product-card';
```

**3. Import in new feature**
```typescript
// app/dashboard/page.tsx
+ import { ProductCard } from '@/components/shared/product-card';
```

**4. Verify no broken imports**
```bash
# Check for old import patterns
rg "from '\\.\\/_components/product-card'" app/

# Should return no results
```

---

### Example: Moving a Hook

#### Initial State
```
app/dashboard/hooks.ts
└── useDashboardFilters()  # Only used in dashboard
```

#### Trigger: Now needed in products
```
Products page needs same filtering logic
```

#### Refactoring Steps

**1. Extract to separate file (if in multi-hook file)**
```bash
# Before: app/dashboard/hooks.ts has multiple hooks
# Create dedicated file
touch hooks/use-filters.ts

# Copy useDashboardFilters → rename to useFilters
```

**2. Generalize the hook (if needed)**
```typescript
// Before (dashboard-specific)
export function useDashboardFilters() {
  const [filters, setFilters] = useState<DashboardFilters>({
    dateFrom: new Date(),
  });
  // ...
}

// After (generalized)
export function useFilters<T extends Record<string, any>>(
  initialFilters: T
) {
  const [filters, setFilters] = useState<T>(initialFilters);
  // ...
}
```

**3. Update imports**
```typescript
// app/dashboard/page.tsx
- import { useDashboardFilters } from './hooks';
+ import { useFilters } from '@/hooks/use-filters';
+ const filters = useFilters({ dateFrom: new Date() });

// app/products/page.tsx
+ import { useFilters } from '@/hooks/use-filters';
+ const filters = useFilters({ category: 'all' });
```

---

### Example: Moving Types

#### Initial State
```typescript
// app/products/types.ts
export interface Product {
  id: string;
  name: string;
  price: number;
}
```

#### Trigger: Dashboard needs Product type
```
Dashboard shows recent products → needs Product interface
```

#### Refactoring Steps

**1. Move to shared types**
```bash
# Create or update types file
touch types/product.ts
```

```typescript
// types/product.ts
export interface Product {
  id: string;
  name: string;
  price: number;
}

export interface CreateProductInput {
  name: string;
  price: number;
}
```

**2. Update imports**
```typescript
// app/products/page.tsx
- import type { Product } from './types';
+ import type { Product } from '@/types/product';

// app/dashboard/page.tsx
+ import type { Product } from '@/types/product';
```

**3. Clean up old file (if empty)**
```bash
# If app/products/types.ts is now empty
rm app/products/types.ts
```

---

### Example: Moving Server Action (Rare)

#### Initial State
```typescript
// app/products/actions.ts
"use server";

export async function createProduct(data: FormData) {
  // ...
}
```

#### Trigger: Multiple features need to create products
```
Dashboard, Admin panel, Bulk import all need createProduct
```

#### Refactoring Steps

**1. Evaluate if truly shared**
```
❓ Is this action REALLY used by multiple features?
❓ Or is it just called from different places in the same feature?

If truly shared (rare) → Move to lib/actions
If same feature, different components → Keep co-located
```

**2. Move to lib/actions (if truly shared)**
```bash
mkdir -p lib/actions
mv app/products/actions.ts lib/actions/products.ts
```

**3. Update imports**
```typescript
// app/products/page.tsx
- import { createProduct } from './actions';
+ import { createProduct } from '@/lib/actions/products';

// app/dashboard/page.tsx
+ import { createProduct } from '@/lib/actions/products';
```

---

## Checklist Before Moving

- [ ] Component/hook/util is ACTUALLY used in 2+ features (not anticipated)
- [ ] File is moved to correct shared location
- [ ] All imports updated to use `@/` path alias
- [ ] No broken imports (verify with `rg` or TypeScript errors)
- [ ] Old file deleted (if now empty)
- [ ] Tests updated (if applicable)

---

## Common Mistakes

### ❌ Moving Too Early
```
"We might need this in the future"
→ DON'T MOVE until actually needed in 2+ places
```

### ❌ Not Generalizing
```typescript
// Still has dashboard-specific naming/logic after moving
export function useDashboardFilters() { }  // In /hooks!

// Should be generalized
export function useFilters<T>() { }
```

### ❌ Forgetting to Update Imports
```
Moved file but forgot to update imports
→ Build fails, components break
```

### ❌ Breaking Feature Isolation
```typescript
// Moving too much creates tight coupling
// Better: Keep features independent, duplicate small utils if needed
```

---

## Finding Candidates for Refactoring

### Find Components Used in Multiple Files
```bash
# Count usages of ProductCard
rg "import.*ProductCard" app/ | wc -l

# If count >= 2 different features, consider moving
```

### Find Duplicated Logic
```bash
# Search for similar function names
rg "function formatCurrency" app/

# If found in 2+ features, extract to lib/
```

### Check Import Patterns
```bash
# Find cross-feature imports (anti-pattern)
rg "import.*app/.+/_components" app/

# These should be moved to components/shared/
```

---

## Example: Complete Refactoring Session

### Scenario
Product card is used in:
1. `app/products/page.tsx`
2. `app/dashboard/page.tsx`
3. `app/search/page.tsx`

### Process

**1. Identify**
```bash
rg "import.*ProductCard" app/
# app/products/page.tsx
# app/dashboard/page.tsx
# app/search/page.tsx
```

**2. Move**
```bash
mv app/products/_components/product-card.tsx \
   components/shared/product-card.tsx
```

**3. Update all imports**
```typescript
// app/products/page.tsx
- import { ProductCard } from './_components/product-card';
+ import { ProductCard } from '@/components/shared/product-card';

// app/dashboard/page.tsx
- import { ProductCard } from '@/app/products/_components/product-card';  // Was already wrong!
+ import { ProductCard } from '@/components/shared/product-card';

// app/search/page.tsx
+ import { ProductCard } from '@/components/shared/product-card';
```

**4. Verify**
```bash
# Check for old imports
rg "from.*\\.\\/_components/product-card" app/
# Should be empty

# Check TypeScript
npm run typecheck
```

**5. Test**
```bash
# Run affected tests
npm run test

# Start dev server, verify UI
npm run dev
```

---

## Decision Matrix

| Scenario | Action |
|----------|--------|
| Used in 1 feature | Keep co-located |
| Used in 2 features | Move to shared |
| Used in 3+ features | Definitely shared |
| "Might be used later" | **DON'T MOVE** (YAGNI) |
| Duplicated across 2+ features | Extract to shared |
| Similar but different logic | Keep separate (don't force abstraction) |
