---
name: tailwind-4
description: >
  Tailwind CSS 4 patterns and best practices.
  Trigger: When styling with Tailwind - cn(), theme variables, @theme configuration.
license: Apache-2.0
metadata:
  author: gentleman-programming
  version: "2.0"
  tailwind_version: "4.1.18"
---

## Tailwind CSS 4 - Key Changes from v3

### Breaking Changes
| v3 | v4 | Notes |
|----|----|----|
| `@tailwind base/components/utilities` | `@import "tailwindcss"` | Single import |
| `tailwind.config.js` | CSS `@theme` directive | Config in CSS |
| `postcss: tailwindcss` | `@tailwindcss/postcss` | New package |
| `shadow-sm` | `shadow-xs` | Renamed |
| `rounded-sm` | `rounded-xs` | Renamed |
| `blur-sm` | `blur-xs` | Renamed |
| `outline-none` | `outline-hidden` | For a11y |
| `ring` | `ring-3` | Default changed to 1px |
| `@layer utilities { .foo {} }` | `@utility foo {}` | New directive |

### Browser Support
- Safari 16.4+
- Chrome 111+
- Firefox 128+

## Installation (Next.js)

```bash
pnpm add tailwindcss@latest @tailwindcss/postcss@latest clsx tailwind-merge
```

**postcss.config.js:**
```js
module.exports = {
  plugins: {
    "@tailwindcss/postcss": {},
  },
}
```

**globals.css:**
```css
@import "tailwindcss";

@theme {
  --font-sans: "Inter", sans-serif;
  --breakpoint-small: 1024px;
  --radius-rounded: 8px;
}
```

## Styling Decision Tree

```
Tailwind class exists?  → className="..."
Dynamic value?          → style={{ width: `${x}%` }}
Conditional styles?     → cn("base", condition && "variant")
Static only?            → className="..." (no cn() needed)
Library can't use class?→ style prop with CSS variables
```

## Critical Rules

### Never Use var() in className

```typescript
// ❌ NEVER: var() in className
<div className="bg-[var(--color-primary)]" />

// ✅ ALWAYS: Use CSS classes that reference variables
// Define in globals.css:
.bg-primary { background-color: var(--color-primary); }
// Then use:
<div className="bg-primary" />
```

### Never Use Hex Colors in className

```typescript
// ❌ NEVER: Hex colors
<p className="text-[#ffffff]" />

// ✅ ALWAYS: Tailwind color classes
<p className="text-white" />
```

### Variables Syntax Changed

```typescript
// ❌ v3 syntax
<div className="bg-[--brand-color]" />

// ✅ v4 syntax - use parentheses
<div className="bg-(--brand-color)" />
```

## The cn() Utility

```typescript
// lib/util/cn.ts
import { clsx, type ClassValue } from "clsx"
import { twMerge } from "tailwind-merge"

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs))
}

// Alias for backwards compatibility
export const clx = cn
```

### When to Use cn()

```typescript
// ✅ Conditional classes
<div className={cn("base-class", isActive && "active-class")} />

// ✅ Merging with potential conflicts
<button className={cn("px-4 py-2", className)} />

// ✅ Multiple conditions
<div className={cn(
  "rounded-lg border",
  variant === "primary" && "bg-blue-500 text-white",
  disabled && "opacity-50 cursor-not-allowed"
)} />
```

### When NOT to Use cn()

```typescript
// ❌ Static classes - unnecessary wrapper
<div className={cn("flex items-center gap-2")} />

// ✅ Just use className directly
<div className="flex items-center gap-2" />
```

## @theme Configuration

```css
@import "tailwindcss";

@theme {
  /* Typography */
  --font-sans: "Inter", -apple-system, sans-serif;
  --font-display: "Satoshi", sans-serif;

  /* Breakpoints */
  --breakpoint-xs: 475px;
  --breakpoint-3xl: 1920px;

  /* Colors (extend, don't override) */
  --color-brand: #3b82f6;
  --color-brand-hover: #2563eb;

  /* Spacing/Sizing */
  --spacing-18: 4.5rem;
  --width-8xl: 100rem;

  /* Border Radius */
  --radius-soft: 2px;
  --radius-rounded: 8px;

  /* Animations */
  --animate-fade-in: fade-in 200ms ease-out;

  @keyframes fade-in {
    from { opacity: 0; }
    to { opacity: 1; }
  }
}
```

## @utility Directive

```css
/* Simple utility */
@utility content-container {
  max-width: 1440px;
  width: 100%;
  margin-inline: auto;
  padding-inline: 1.5rem;
}

/* Typography utilities */
@utility text-small-regular {
  font-size: 0.75rem;
  line-height: 1.25rem;
  font-weight: 400;
}

/* CANNOT have pseudo-classes/elements in @utility */
/* Use regular CSS for those: */
.btn:hover {
  background-color: var(--color-brand-hover);
}
```

## CSS Variables Pattern

```css
:root {
  /* UI Colors - semantic tokens */
  --ui-fg-base: #111827;
  --ui-fg-subtle: #4b5563;
  --ui-fg-muted: #9ca3af;
  --ui-bg-base: #ffffff;
  --ui-bg-subtle: #f9fafb;
  --ui-border-base: #e5e7eb;
}

.dark {
  --ui-fg-base: #f9fafb;
  --ui-bg-base: #111827;
  /* ... */
}

/* Map to utility classes */
.text-ui-fg-base { color: var(--ui-fg-base); }
.bg-ui-bg-base { background-color: var(--ui-bg-base); }
.border-ui-border-base { border-color: var(--ui-border-base); }
```

## Common Patterns

### Responsive

```typescript
<div className="w-full md:w-1/2 lg:w-1/3" />
<div className="hidden md:block" />
<div className="text-sm md:text-base lg:text-lg" />
```

### Dark Mode

```typescript
<div className="bg-white dark:bg-slate-900" />
<p className="text-gray-900 dark:text-white" />
```

### States (v4 hover works only with pointer devices)

```typescript
// v4: hover only triggers with pointer devices (not touch)
<button className="hover:bg-blue-600 focus:ring-2 active:scale-95" />

// If you need touch hover, override:
// @custom-variant hover (&:hover);
```

### Focus Visible

```typescript
// ✅ Use outline-hidden for a11y-safe invisible outline
<button className="focus-visible:outline-hidden focus-visible:ring-2" />

// ❌ outline-none now means outline-style: none (visible in forced colors)
```

### Important Modifier (v4)

```typescript
// ❌ v3 syntax (deprecated)
<div className="!bg-red-500" />

// ✅ v4 syntax - at the end
<div className="bg-red-500!" />
```

### Arbitrary Values

```typescript
// ✅ OK for one-off values
<div className="w-[327px]" />
<div className="grid-cols-[1fr_2fr_1fr]" />

// ✅ v4 variable syntax
<div className="bg-(--brand-color)" />

// ❌ Don't use for colors
<div className="bg-[#1e293b]" />
```

## Migration from @medusajs/ui

If migrating from MedusaJS UI:

1. Remove `@medusajs/ui` and `@medusajs/ui-preset`
2. Create UI components in `modules/common/components/ui/`
3. Implement: Button, Text, Heading, Container, Table, Badge, etc.
4. Create CSS variables for `ui-*` color tokens in globals.css
5. Replace imports from `@medusajs/ui` to `@/modules/common/components/ui`

## Keywords
tailwind, css, tailwind-4, styling, cn, clx, utility classes, @theme, @utility, css variables
