---
name: react-19
description: >
  React 19 patterns with React Compiler.
  Trigger: When writing React components - no useMemo/useCallback needed.
license: Apache-2.0
metadata:
  author: gentleman-programming
  version: "1.0"
---

## React Compiler (Opt-In)

The React Compiler eliminates the need for manual memoization — but it must be **explicitly enabled**. It is NOT active by default.

**Installation:**
```bash
npm install -D babel-plugin-react-compiler@latest
```

**Next.js (next.config.ts):**
```typescript
const nextConfig = {
  reactCompiler: true,
};
```

**Other projects (babel.config.js):**
```javascript
module.exports = {
  plugins: [
    'babel-plugin-react-compiler', // must run first!
  ],
};
```

> If the React Compiler is NOT enabled in the project, continue using `useMemo` / `useCallback` normally. Dropping them without the compiler causes real performance regressions.

## No Manual Memoization (REQUIRES React Compiler enabled)

```typescript
// ✅ React Compiler handles optimization automatically (when enabled)
function Component({ items }) {
  const filtered = items.filter(x => x.active);
  const sorted = filtered.sort((a, b) => a.name.localeCompare(b.name));

  const handleClick = (id) => {
    console.log(id);
  };

  return <List items={sorted} onClick={handleClick} />;
}

// ❌ NEVER: Manual memoization (when React Compiler is active)
const filtered = useMemo(() => items.filter(x => x.active), [items]);
const handleClick = useCallback((id) => console.log(id), []);
```

## Imports (REQUIRED)

```typescript
// ✅ ALWAYS: Named imports
import { useState, useEffect, useRef } from "react";

// ❌ NEVER
import React from "react";
import * as React from "react";
```

## Server Components First

```typescript
// ✅ Server Component (default) - no directive
export default async function Page() {
  const data = await fetchData();
  return <ClientComponent data={data} />;
}

// ✅ Client Component - only when needed
"use client";
export function Interactive() {
  const [state, setState] = useState(false);
  return <button onClick={() => setState(!state)}>Toggle</button>;
}
```

## When to use "use client"

- useState, useEffect, useRef, useContext
- Event handlers (onClick, onChange)
- Browser APIs (window, localStorage)

## use() Hook

```typescript
import { use } from "react";

// Read promises (suspends until resolved)
function Comments({ promise }) {
  const comments = use(promise);
  return comments.map(c => <div key={c.id}>{c.text}</div>);
}

// Conditional context (not possible with useContext!)
function Theme({ showTheme }) {
  if (showTheme) {
    const theme = use(ThemeContext);
    return <div style={{ color: theme.primary }}>Themed</div>;
  }
  return <div>Plain</div>;
}
```

## Actions & useActionState

```typescript
"use server";
async function submitForm(formData: FormData) {
  await saveToDatabase(formData);
  revalidatePath("/");
}

// With pending state
import { useActionState } from "react";

function Form() {
  const [state, action, isPending] = useActionState(submitForm, null);
  return (
    <form action={action}>
      <button disabled={isPending}>
        {isPending ? "Saving..." : "Save"}
      </button>
    </form>
  );
}
```

## ref as Prop (No forwardRef)

```typescript
// ✅ React 19: ref is just a prop
function Input({ ref, ...props }) {
  return <input ref={ref} {...props} />;
}

// ❌ Old way (unnecessary now)
const Input = forwardRef((props, ref) => <input ref={ref} {...props} />);
```

## useEffectEvent (React 19.2+)

Stable since React 19.2 (October 2025). Separates "event" logic from Effects so props/state used
inside the event handler are always up-to-date **without** adding them to the dependency array.

```typescript
import { useEffect, useEffectEvent } from "react";

function ChatRoom({ roomId, theme }) {
  const onConnected = useEffectEvent(() => {
    showNotification("Connected!", theme); // reads latest `theme` — not a dependency
  });

  useEffect(() => {
    const connection = createConnection(serverUrl, roomId);
    connection.on("connected", () => onConnected());
    connection.connect();
    return () => connection.disconnect();
  }, [roomId]); // ✅ theme is NOT listed — Effect Events are not dependencies
}
```

**Rules:**
- `useEffectEvent` functions must **only be called from inside Effects** — never from JSX or other hooks.
- Do NOT include them in the Effect dependency array (the linter knows this).
- Do NOT use them to skip dependencies that the Effect genuinely depends on — that hides bugs.

> Ref: [react.dev — useEffectEvent](https://react.dev/reference/react/useEffectEvent)

## Keywords
react, react 19, react 19.2, compiler, useMemo, useCallback, server components, use hook, useEffectEvent, effect event
