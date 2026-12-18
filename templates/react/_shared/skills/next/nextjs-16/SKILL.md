---
name: nextjs-16
description: >
  Next.js 16 App Router patterns — Cache Components, proxy.ts, Turbopack, React Compiler.
  Trigger: When working with Next.js - routing, Server Actions, data fetching, caching.
license: Apache-2.0
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Breaking Changes from Next.js 15

| Change | Before (15) | Now (16) |
|--------|-------------|----------|
| **Middleware** | `middleware.ts` | **`proxy.ts`** (renamed, Node.js runtime) |
| **Bundler** | Webpack default | **Turbopack** default |
| **React Compiler** | Experimental | **Stable** (`reactCompiler: true`) |
| **Caching** | `experimental.ppr` / `experimental.dynamicIO` | **`cacheComponents: true`** |
| **`revalidateTag()`** | Single arg | **Requires `cacheLife` profile as 2nd arg** |
| **params/searchParams** | Could be sync | **Must be async** (`await params`) |
| **Parallel routes** | `default.js` optional | **`default.js` required** for all slots |
| **`next lint`** | Built-in | **Removed** — use ESLint/Biome directly |
| **Node.js** | 18+ | **20.9+** minimum |

## App Router File Conventions

```
app/
├── layout.tsx          # Root layout (required)
├── page.tsx            # Home page (/)
├── loading.tsx         # Loading UI (Suspense)
├── error.tsx           # Error boundary
├── not-found.tsx       # 404 page
├── (auth)/             # Route group (no URL impact)
│   ├── login/page.tsx  # /login
│   └── signup/page.tsx # /signup
├── api/
│   └── route.ts        # API handler
└── _components/        # Private folder (not routed)
```

## proxy.ts (Replaces middleware.ts)

```typescript
// proxy.ts (root level) — runs on Node.js runtime
import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

export default function proxy(request: NextRequest) {
  const token = request.cookies.get("token");

  if (!token && request.nextUrl.pathname.startsWith("/dashboard")) {
    return NextResponse.redirect(new URL("/login", request.url));
  }

  return NextResponse.next();
}

export const config = {
  matcher: ["/dashboard/:path*"],
};
```

**ALWAYS** use `proxy.ts`, **NEVER** `middleware.ts` (deprecated).

## Server Components (Default)

```typescript
// No directive needed — async by default
// params and searchParams MUST be awaited
export default async function Page({
  params,
  searchParams,
}: {
  params: Promise<{ id: string }>;
  searchParams: Promise<{ q?: string }>;
}) {
  const { id } = await params;
  const { q } = await searchParams;
  const data = await db.query({ id, q });
  return <Component data={data} />;
}
```

## Cache Components (new in 16)

```typescript
// Enable in next.config.ts
const nextConfig = {
  cacheComponents: true,
};

// Use "use cache" directive
"use cache";

export default async function CachedPage() {
  const data = await fetchExpensiveData();
  return <Dashboard data={data} />;
}

// Cache a function
async function getProducts() {
  "use cache";
  return await db.products.findMany();
}
```

## Server Actions

```typescript
// app/actions.ts
"use server";

import { revalidateTag, updateTag, refresh } from "next/cache";

// revalidateTag now requires cacheLife profile
export async function revalidateProducts() {
  revalidateTag("products", "max"); // SWR behavior
}

// updateTag — read-your-writes (Server Actions only)
export async function updateProduct(id: string, data: ProductData) {
  await db.products.update(id, data);
  updateTag(`product-${id}`); // User sees changes immediately
}

// refresh — refresh uncached data (Server Actions only)
export async function markAsRead(id: string) {
  await db.notifications.markAsRead(id);
  refresh(); // Refreshes dynamic data on the page
}

// Form action
export async function createUser(formData: FormData) {
  const name = formData.get("name") as string;
  await db.users.create({ data: { name } });
  revalidateTag("users", "max");
  redirect("/users");
}
```

## Data Fetching

```typescript
// Parallel
async function Page() {
  const [users, posts] = await Promise.all([
    getUsers(),
    getPosts(),
  ]);
  return <Dashboard users={users} posts={posts} />;
}

// Streaming with Suspense
<Suspense fallback={<Loading />}>
  <SlowComponent />
</Suspense>
```

## Route Handlers (API)

```typescript
// app/api/users/route.ts
import { NextRequest, NextResponse } from "next/server";

export async function GET(request: NextRequest) {
  const users = await db.users.findMany();
  return NextResponse.json(users);
}

export async function POST(request: NextRequest) {
  const body = await request.json();
  const user = await db.users.create({ data: body });
  return NextResponse.json(user, { status: 201 });
}
```

## React Compiler (Stable in 16)

```typescript
// next.config.ts
const nextConfig = {
  reactCompiler: true, // No longer experimental
};
```

No more manual `useMemo`, `useCallback`, or `React.memo`. The compiler handles it.

## Metadata

```typescript
// Static
export const metadata = {
  title: "My App",
  description: "Description",
};

// Dynamic — params is async
export async function generateMetadata({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  const product = await getProduct(id);
  return { title: product.name };
}
```

## Parallel Routes — default.js Required

```
app/
├── @sidebar/
│   ├── default.tsx     # REQUIRED in Next.js 16
│   └── page.tsx
├── @main/
│   ├── default.tsx     # REQUIRED in Next.js 16
│   └── page.tsx
└── layout.tsx
```

```typescript
// app/@sidebar/default.tsx
export default function Default() {
  return null; // or notFound()
}
```

## next.config.ts

```typescript
import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Turbopack is default — no config needed
  // Use --webpack flag to opt out

  // Enable Cache Components (required for 'use cache: private' directive)
  cacheComponents: true,

  // Enable React Compiler (stable)
  reactCompiler: true,

  // Turbopack file system caching (beta)
  experimental: {
    turbopackFileSystemCacheForDev: true,
  },
};

export default nextConfig;
```

## React 19.2 Features Available

- **`useEffectEvent()`**: Extract non-reactive logic from Effects
- **`<Activity/>`**: Render background UI with `display: none` while keeping state
- **View Transitions** (`<ViewTransition>`): Animate route/element transitions — **canary only**, not in 19.2 stable

## server-only Package

```typescript
import "server-only";

export async function getSecretData() {
  return db.secrets.findMany();
}
```
