# Common Questions

## File Placement

### Q: ¿Dónde van los constants/config de una feature?

**A:** Aplica la regla de 2+:
- **1 feature**: `app/{feature}/constants.ts`
- **2+ features**: `config/{domain}.ts`

**Examples:**
```typescript
// Used only in dashboard
// app/dashboard/constants.ts
export const DASHBOARD_REFRESH_INTERVAL = 5000;

// Used in multiple features
// config/api.ts
export const API_TIMEOUT = 10000;
export const API_RETRY_ATTEMPTS = 3;
```

---

### Q: ¿Dónde van los tests?

**A:** Co-located junto al archivo que testean.

**Examples:**
```
components/shared/product-card.tsx
components/shared/product-card.test.tsx

app/dashboard/_components/stats-card.tsx
app/dashboard/_components/stats-card.test.tsx

lib/api/products.ts
lib/api/products.test.ts
```

**Test utilities (shared):**
```
tests/
├── setup.ts              # Vitest/Jest setup
├── helpers/              # Shared test helpers
│   └── render.tsx        # Custom render with providers
└── mocks/                # Shared mocks
    └── handlers.ts       # MSW handlers
```

---

### Q: ¿Dónde van los CSS/styles?

**A:** Tailwind en `className`. CSS global solo cuando absolutamente necesario.

**Examples:**
```typescript
// ✅ PREFER: Tailwind
<div className="bg-blue-500 text-white p-4">Content</div>

// ✅ OK: CSS Modules for complex styles
// app/dashboard/_components/stats-card.module.css
import styles from './stats-card.module.css';

// ❌ AVOID: Global CSS unless truly global
// app/globals.css (only for resets, fonts, etc.)
```

---

### Q: ¿Dónde van los tipos generados (Prisma, API codegen)?

**A:** Folder dedicado `generated/` en root, luego re-exportar tipos útiles.

**Example:**
```
generated/              # Auto-generated (gitignored usually)
└── prisma/
    └── index.d.ts

types/
└── database.ts         # Re-export + extend Prisma types

// types/database.ts
export type { User, Product } from '@/generated/prisma';

export type UserWithPosts = User & {
  posts: Post[];
};
```

---

### Q: ¿Puedo tener subcarpetas en `_components/`?

**A:** Sí, cuando tengas muchos componentes relacionados.

**Example:**
```
app/dashboard/_components/
├── stats/
│   ├── stats-card.tsx
│   ├── stats-chart.tsx
│   └── stats-summary.tsx
├── filters/
│   ├── date-filter.tsx
│   └── status-filter.tsx
└── header.tsx

// Still import with full path
import { StatsCard } from './_components/stats/stats-card';
```

---

### Q: ¿Dónde van las imágenes y assets?

**A:** Carpeta `public/` en root.

**Structure:**
```
public/
├── images/
│   ├── logo.svg
│   └── hero.png
├── fonts/
│   └── custom-font.woff2
└── icons/
    └── favicon.ico

// Usage
<Image src="/images/logo.svg" alt="Logo" />
```

---

### Q: ¿Dónde van los emails (templates de correo)?

**A:** Depende del sistema:

**React Email / Resend:**
```
emails/                 # Root level
├── welcome.tsx
├── reset-password.tsx
└── components/
    └── email-layout.tsx
```

**Plain HTML:**
```
lib/email/
├── templates/
│   ├── welcome.html
│   └── reset-password.html
└── send-email.ts
```

---

### Q: ¿Dónde van los scripts de utilidad (seeds, migrations)?

**A:** Carpeta `scripts/` en root.

**Example:**
```
scripts/
├── seed.ts             # Database seeding
├── migrate.ts          # Custom migrations
└── generate-types.ts   # Code generation

// Run with tsx
npx tsx scripts/seed.ts
```

---

### Q: ¿Dónde van los webhooks handlers?

**A:** `app/api/webhooks/` con Route Handlers.

**Example:**
```
app/api/webhooks/
├── stripe/
│   └── route.ts        # POST /api/webhooks/stripe
├── github/
│   └── route.ts        # POST /api/webhooks/github
└── clerk/
    └── route.ts        # POST /api/webhooks/clerk

// app/api/webhooks/stripe/route.ts
import { NextRequest } from 'next/server';

export async function POST(req: NextRequest) {
  const event = await req.json();
  // Handle webhook
  return new Response('OK', { status: 200 });
}
```

---

### Q: ¿Dónde van los cron jobs / scheduled tasks?

**A:** Depende del deploy:

**Vercel Cron:**
```
app/api/cron/
└── daily-cleanup/
    └── route.ts

// vercel.json
{
  "crons": [{
    "path": "/api/cron/daily-cleanup",
    "schedule": "0 0 * * *"
  }]
}
```

**Standalone scripts:**
```
scripts/cron/
├── daily-cleanup.ts
└── hourly-sync.ts
```

---

### Q: ¿Dónde van los context providers de React?

**A:** Depende del scope:

**Global providers (auth, theme):**
```
lib/providers/
├── auth-provider.tsx
└── theme-provider.tsx

// app/layout.tsx
import { AuthProvider } from '@/lib/providers/auth-provider';

export default function RootLayout({ children }) {
  return (
    <html>
      <body>
        <AuthProvider>{children}</AuthProvider>
      </body>
    </html>
  );
}
```

**Feature-specific providers:**
```
app/dashboard/_providers/
└── dashboard-provider.tsx

// app/dashboard/layout.tsx
import { DashboardProvider } from './_providers/dashboard-provider';
```

---

### Q: ¿Dónde van los custom hooks de third-party libraries?

**A:** Si son wrappers compartidos → `/hooks`. Si son específicos → co-located.

**Example:**
```
// Shared wrapper (usado en múltiples features)
// hooks/use-toast.ts
import { toast as sonnerToast } from 'sonner';

export function useToast() {
  return {
    success: (msg: string) => sonnerToast.success(msg),
    error: (msg: string) => sonnerToast.error(msg),
  };
}

// Feature-specific wrapper
// app/dashboard/hooks.ts
export function useDashboardToast() {
  const toast = useToast();
  return {
    notifyUpdate: () => toast.success('Dashboard updated'),
  };
}
```

---

### Q: ¿Dónde van las funciones de utilidad de fechas?

**A:** `lib/date.ts` o `lib/utils/date.ts` si son compartidas.

**Example:**
```typescript
// lib/date.ts
import { format, formatDistance } from 'date-fns';
import { es } from 'date-fns/locale';

export function formatDate(date: Date): string {
  return format(date, 'PPP', { locale: es });
}

export function timeAgo(date: Date): string {
  return formatDistance(date, new Date(), { locale: es, addSuffix: true });
}
```

---

### Q: ¿Dónde van los error boundaries?

**A:** 
- **Global**: `app/error.tsx` (Next.js convention)
- **Feature-specific**: `app/{feature}/error.tsx`
- **Reusable component**: `components/shared/error-boundary.tsx`

**Example:**
```
app/
├── error.tsx                  # Global error boundary
└── dashboard/
    └── error.tsx              # Dashboard-specific errors

components/shared/
└── error-boundary.tsx         # Reusable component (if needed)
```

---

### Q: ¿Dónde van los middlewares personalizados?

**A:** 
- **Next.js middleware**: `middleware.ts` (root)
- **Custom middleware logic**: `lib/middleware/`

**Example:**
```
middleware.ts              # Next.js middleware (auth, redirects)

lib/middleware/
├── with-auth.ts          # Auth middleware helper
├── with-logging.ts       # Logging middleware
└── rate-limit.ts         # Rate limiting logic

// middleware.ts
import { withAuth } from '@/lib/middleware/with-auth';

export default withAuth(async function middleware(req) {
  // Your middleware logic
});
```

---

### Q: ¿Dónde van los layouts compartidos?

**A:** Depende del scope:

**App-level**: `app/layout.tsx`
**Route group**: `app/(app)/layout.tsx`
**Feature**: `app/dashboard/layout.tsx`
**Reusable component**: `components/shared/layouts/`

**Example:**
```
app/
├── layout.tsx                      # Root layout
├── (auth)/layout.tsx               # Auth pages layout
└── (app)/layout.tsx                # Main app layout

components/shared/layouts/
└── two-column-layout.tsx           # Reusable layout component
```

---

### Q: ¿Dónde van los HOCs (Higher-Order Components)?

**A:** `lib/hoc/` si son compartidos, co-located si específicos.

**Example:**
```typescript
// lib/hoc/with-auth.tsx
export function withAuth<P extends object>(
  Component: React.ComponentType<P>
) {
  return function AuthenticatedComponent(props: P) {
    const { user } = useAuth();
    if (!user) redirect('/login');
    return <Component {...props} />;
  };
}

// Usage
const ProtectedPage = withAuth(DashboardPage);
```

**Note:** En Next.js 15, PREFER middleware o Server Components para auth.

---

### Q: ¿Dónde van las configuraciones de third-party libraries?

**A:** `lib/` o `config/` dependiendo del tipo.

**Example:**
```
lib/
├── prisma.ts             # Prisma client singleton
├── stripe.ts             # Stripe client config
└── resend.ts             # Resend email client

config/
├── site.ts               # Site metadata
└── seo.ts                # SEO defaults

// lib/prisma.ts
import { PrismaClient } from '@prisma/client';

const globalForPrisma = globalThis as unknown as {
  prisma: PrismaClient | undefined;
};

export const db = globalForPrisma.prisma ?? new PrismaClient();

if (process.env.NODE_ENV !== 'production') globalForPrisma.prisma = db;
```

---

### Q: ¿Dónde van los archivos de internacionalización (i18n)?

**A:** `locales/` o `i18n/` en root.

**Example:**
```
locales/
├── en/
│   ├── common.json
│   ├── dashboard.json
│   └── errors.json
└── es/
    ├── common.json
    ├── dashboard.json
    └── errors.json

// Or structured by feature
i18n/
├── config.ts
└── translations/
    ├── common/
    │   ├── en.json
    │   └── es.json
    └── dashboard/
        ├── en.json
        └── es.json
```

---

## Edge Cases

### Q: ¿Qué pasa si un componente se usa en 1 feature pero tiene 10 sub-componentes?

**A:** Crea subcarpetas en `_components/`:

```
app/dashboard/_components/
└── stats/
    ├── stats-card.tsx              # Main component
    ├── stats-header.tsx            # Sub-component
    ├── stats-chart.tsx             # Sub-component
    └── stats-footer.tsx            # Sub-component
```

---

### Q: ¿Qué pasa si necesito importar tipos de otra feature temporalmente?

**A:** **NEVER do this**. Extract to shared immediately:

```
// ❌ WRONG (even temporarily)
import type { DashboardStats } from '@/app/dashboard/types';

// ✅ CORRECT
// Move DashboardStats to types/dashboard.ts first
import type { DashboardStats } from '@/types/dashboard';
```

---

### Q: ¿Puedo tener `components/` Y `components/shared/`?

**A:** No, es redundante. Choose one:

**Option A (Recommended):**
```
components/
├── ui/           # shadcn primitives
└── shared/       # Business components
```

**Option B:**
```
components/
├── ui/           # shadcn primitives
├── forms/        # Form components
├── layouts/      # Layout components
└── charts/       # Chart components
```

Pick the structure that makes sense for your domain.

---

### Q: ¿Dónde van los custom React Server Components utilities?

**A:** `lib/` con "server-only" package.

```typescript
// lib/server-utils.ts
import 'server-only';

export async function getServerData() {
  // Server-only logic
  const secret = process.env.SECRET_KEY;
  return fetchData(secret);
}
```

---

### Q: ¿Cuándo crear un monorepo vs mantener estructura simple?

**A:** 

**Stay simple if:**
- 1 Next.js app
- < 50k lines of code
- 1 team

**Consider monorepo if:**
- Multiple apps (web + mobile + admin)
- Shared packages between apps
- Multiple teams
- Need independent deployments

**Example monorepo structure:**
```
packages/
├── web/              # Next.js app (this skill applies here)
├── mobile/           # React Native
├── admin/            # Admin panel
└── shared/           # Shared code
    ├── ui/
    ├── utils/
    └── types/
```
