---
name: nextjs-architecture
description: >
  Next.js 16 project folder structure and file organization patterns.
  Trigger: When creating files/folders, organizing code, deciding where code should live.
license: Apache-2.0
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Related Generic Skills

- `nextjs-16` - App Router, Server Actions, metadata, proxy.ts
- `react-19` - Components, hooks, React Compiler
- `typescript` - Type patterns, interfaces, generics
- `tailwind-4` - Styling, cn() utility
- `zod-4` - Schema validation, `zustand-5` - State management

## When to Use

- Creating new files or folders in Next.js project
- Deciding where to place components, hooks, utils, types
- Refactoring code from feature-specific to shared
- Unsure about import paths or file naming
- Setting up new Next.js 16 project structure

## Project Structure

```
proyecto/
├── app/                           # Next.js 16 App Router
│   ├── (auth)/                    # Route group
│   │   └── login/
│   │       ├── page.tsx
│   │       ├── actions.ts         # Server Actions (co-located)
│   │       └── _components/       # Private components (login only)
│   ├── (app)/                     # Main app
│   │   ├── dashboard/
│   │   │   ├── page.tsx
│   │   │   ├── actions.ts         # Feature-specific Server Actions
│   │   │   ├── hooks.ts           # Feature-specific hooks
│   │   │   ├── utils.ts           # Feature-specific utils
│   │   │   ├── types.ts           # Feature-specific types
│   │   │   └── _components/       # Dashboard-only components
│   │   └── products/
│   │       ├── page.tsx
│   │       ├── [id]/page.tsx
│   │       ├── actions.ts
│   │       └── _components/
│   └── api/                       # Route handlers (webhooks, external APIs)
│       └── webhooks/route.ts
│
├── components/                    # Shared components (2+ features)
│   ├── ui/                        # shadcn/ui primitives
│   │   ├── button.tsx
│   │   └── input.tsx
│   └── shared/                    # Business components (2+ features)
│       └── product-card.tsx
│
├── lib/                           # Shared utilities
│   ├── utils.ts                   # cn() and helpers
│   ├── api/                       # API clients (by resource)
│   │   ├── client.ts              # Base config
│   │   └── products.ts            # Product endpoints
│   └── validations/               # Shared Zod schemas
│       └── product.ts
│
├── hooks/                         # Shared hooks (2+ features)
│   └── use-auth.ts
│
├── types/                         # Shared types (2+ features)
│   └── api.ts
│
├── store/                         # Zustand global state
│   └── auth.ts
│
├── config/                        # App configuration
│   └── site.ts
│
└── proxy.ts                       # Next.js proxy (renamed from middleware.ts in v16)
```

## Critical Patterns

### Rule of 2+ (Golden Rule)

```
Used in 1 feature?   → Co-located in app/{feature}/
Used in 2+ features? → Shared folder (components/, hooks/, lib/, types/)
```

### File Placement Decision Tree

```
Component?
  ├─ shadcn/ui primitive?    → components/ui/
  ├─ Used in 2+ features?    → components/shared/
  └─ Used in 1 feature?      → app/{feature}/_components/

Hook?
  ├─ Used in 2+ features?    → hooks/
  └─ Used in 1 feature?      → app/{feature}/hooks.ts

Util/Helper?
  ├─ Used in 2+ features?    → lib/
  └─ Used in 1 feature?      → app/{feature}/utils.ts

Type?
  ├─ Used in 2+ features?    → types/
  └─ Used in 1 feature?      → app/{feature}/types.ts

Server Action?
  ├─ Highly shared (auth)?   → lib/actions/
  └─ Feature-specific?       → app/{feature}/actions.ts

API Client?
  └─ Always shared           → lib/api/{resource}.ts

Validation (Zod)?
  ├─ Used in 2+ features?    → lib/validations/
  └─ Used in 1 feature?      → app/{feature}/validations.ts

Zustand Store?
  └─ Always shared           → store/{domain}.ts
```

### Naming Conventions

| Type | Convention | Example |
|------|-----------|---------|
| Files | kebab-case | `product-card.tsx`, `use-auth.ts` |
| Components | PascalCase | `ProductCard`, `Button` |
| Functions | camelCase | `getProducts`, `formatDate` |
| Constants | UPPER_SNAKE | `API_URL`, `MAX_ITEMS` |
| Types | PascalCase | `Product`, `UserRole` |

### Path Aliases

**tsconfig.json:**
```json
{
  "compilerOptions": {
    "baseUrl": ".",
    "paths": { "@/*": ["./*"] }
  }
}
```

**Usage:**
```typescript
✅ import { Button } from '@/components/ui/button';
✅ import { useAuth } from '@/hooks/use-auth';
❌ import { Button } from '../../../components/ui/button';
```

### Import Rules

1. **ALWAYS use `@/` path aliases** (never relative for shared code)
2. **NEVER import from other features** (`app/feature-a` → `app/feature-b/_components`)
3. **Extract to shared** if needed in 2+ features

### Private Folders (`_` Prefix)

**Next.js Convention:** Folders prefixed with `_` are **not routed**.

```
app/dashboard/
├── _components/      ✅ Private folder (not a route)
│   └── stats.tsx
└── components/       ❌ Creates /dashboard/components route!
```

**Rule:** ALWAYS use `_components/`, `_hooks/`, `_utils/` for co-located code in `app/`.

## Anti-Patterns

| Anti-Pattern | Why Wrong | Fix |
|-------------|-----------|-----|
| Cross-feature imports | Tight coupling | Extract to `components/shared/` |
| Premature abstraction | YAGNI violation | Keep co-located until 2+ uses |
| Global `/actions` folder | Should be co-located | Move to `app/{feature}/actions.ts` |
| PascalCase files | Old convention | Use `kebab-case.tsx` |
| Relative imports | Hard to refactor | Use `@/` aliases |
| Using `src/` folder | Unnecessary (2026) | Use root structure |
| `any` without reason | Type safety loss | Use specific types or `unknown` |

See [assets/examples-wrong.md](assets/examples-wrong.md) for detailed anti-pattern examples.

## When to Move from Specific to Shared

```
Step 1: Code used in 1 feature → Keep co-located
Step 2: Code used in 2 features → Move to shared folder
Step 3: "Might use later" → WAIT (YAGNI principle)
```

**Process:**
1. Move file to shared location
2. Update all imports to use `@/` alias
3. Verify no broken imports
4. Delete old file if empty

See [assets/refactoring-guide.md](assets/refactoring-guide.md) for step-by-step refactoring.

## Quick Examples

### ✅ Correct Structure

```typescript
// Shared component (used in dashboard + products)
// Location: components/shared/product-card.tsx
export function ProductCard({ product }: ProductCardProps) { }

// Feature-specific component
// Location: app/dashboard/_components/stats-card.tsx
export function StatsCard({ stats }: StatsCardProps) { }

// Shared hook (used in multiple features)
// Location: hooks/use-auth.ts
export function useAuth() { }

// Feature-specific hook
// Location: app/dashboard/hooks.ts
export function useDashboardStats() { }

// Co-located Server Action
// Location: app/products/actions.ts
"use server";
export async function createProduct(data: FormData) { }

// API client (always shared)
// Location: lib/api/products.ts
export async function getProducts() { }
```

### ❌ Common Mistakes

```typescript
// ❌ Cross-feature import
// app/dashboard/page.tsx
import { Filters } from '@/app/products/_components/filters';

// ✅ Extract to shared
import { Filters } from '@/components/shared/filters';

// ❌ Shared component in feature folder
// components/shared/stats-card.tsx (only used in dashboard!)

// ✅ Keep co-located
// app/dashboard/_components/stats-card.tsx

// ❌ Relative import
import { Button } from '../../../components/ui/button';

// ✅ Path alias
import { Button } from '@/components/ui/button';
```

See [assets/examples-correct.md](assets/examples-correct.md) for complete examples.

## Adding New Feature

```bash
# Example: Creating "orders" feature

# 1. Create structure
app/(app)/orders/
├── page.tsx              # Main page
├── actions.ts            # createOrder, updateOrder
├── types.ts              # OrderFilters (if only used here)
└── _components/
    └── order-card.tsx    # Only used in orders

# 2. Import shared components
# In app/orders/page.tsx
import { Button } from '@/components/ui/button';
import { ProductCard } from '@/components/shared/product-card';

# 3. Create API client (if needed)
# lib/api/orders.ts
export async function getOrders() { }

# 4. If order-card needed elsewhere later, move it:
mv app/orders/_components/order-card.tsx \
   components/shared/order-card.tsx
```

## Commands

```bash
# Verify structure
tree -I 'node_modules|.next' -L 3

# Find components used in 2+ places (candidates for shared)
rg "import.*ProductCard" app/ -t ts

# Find cross-feature imports (anti-pattern)
rg "import.*app/.+/_components" app/

# Find relative imports (should use @/)
rg "import.*\.\./\.\./\.\." app/

# Count component usage
rg "import.*UserBadge" app/ | wc -l
```

## Tech Stack Context

This structure works with:
- **shadcn/ui** → `/components/ui` (primitives)
- **Zustand** → `/store` (global state)
- **Server Actions** → co-located in `app/{feature}/actions.ts`
- **Zod** → `/lib/validations` (shared schemas)

For usage patterns, see related skills: `nextjs-16`, `react-19`, `zod-4`, `zustand-5`

## Resources

- **Correct Examples**: [assets/examples-correct.md](assets/examples-correct.md)
- **Anti-Patterns**: [assets/examples-wrong.md](assets/examples-wrong.md)
- **Refactoring Guide**: [assets/refactoring-guide.md](assets/refactoring-guide.md)
- **Common Questions**: [assets/common-questions.md](assets/common-questions.md)
