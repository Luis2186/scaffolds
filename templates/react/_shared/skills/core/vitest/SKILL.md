---
name: vitest
description: "Trigger: Vitest, unit test, React Testing Library, RTL, component test, hook test, render, screen, mock. Vitest + React Testing Library unit/integration testing for React."
license: Apache-2.0
metadata:
  author: prowler-cloud
  version: "1.0"
---

> **For E2E tests**: Use the `playwright` skill.
> This skill covers **unit/integration tests** with Vitest + React Testing Library.

## Project Configuration (REQUIRED)

Without this config, DOM matchers (`toBeInTheDocument()`) and global APIs (`describe`, `it`, `expect`) will not work.

```typescript
// vitest.config.ts
import { defineConfig } from 'vitest/config'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  test: {
    environment: 'jsdom',      // or 'happy-dom' (faster, but less spec-compliant)
    globals: true,             // exposes describe/it/expect without imports
    setupFiles: ['./vitest.setup.ts'],
    clearMocks: true,          // auto-clear vi.fn() call history between tests (replaces afterEach)
    // mockReset: true,        // stronger: also resets implementations — use if you prefer explicit mocks
  },
})
```

```typescript
// vitest.setup.ts
import '@testing-library/jest-dom'
// Adds: toBeInTheDocument, toBeVisible, toHaveValue, toBeDisabled, etc.
```

> Without `environment: 'jsdom'` the browser globals (`document`, `window`) do not exist and
> all RTL renders throw. Without `setupFiles` importing `@testing-library/jest-dom`, matchers
> like `toBeInTheDocument()` are undefined and tests fail at runtime.

---

## Test Structure (REQUIRED)

Use **Given/When/Then** (AAA) pattern with comments:

```typescript
it("should update the counter when increment button is clicked", async () => {
  // Given - Arrange
  const user = userEvent.setup();
  render(<Counter initialCount={0} />);

  // When - Act
  await user.click(screen.getByRole("button", { name: /increment/i }));

  // Then - Assert
  expect(screen.getByText("1")).toBeInTheDocument();
});
```

---

## Describe Block Organization

```typescript
describe("ComponentName", () => {
  describe("when [condition]", () => {
    it("should [expected behavior]", () => {});
  });
});
```

**Group by behavior, NOT by method.**

---

## Query Priority (REQUIRED)

| Priority | Query | Use Case |
|----------|-------|----------|
| 1 | `getByRole` | Buttons, inputs, headings |
| 2 | `getByLabelText` | Form fields |
| 3 | `getByPlaceholderText` | Inputs without label |
| 4 | `getByText` | Static text |
| 5 | `getByTestId` | Last resort only |

```typescript
// ✅ GOOD
screen.getByRole("button", { name: /submit/i });
screen.getByLabelText(/email/i);

// ❌ BAD
container.querySelector(".btn-primary");
```

---

## userEvent over fireEvent (REQUIRED)

```typescript
// ✅ ALWAYS use userEvent
const user = userEvent.setup();
await user.click(button);
await user.type(input, "hello");

// ❌ NEVER use fireEvent for interactions
fireEvent.click(button);
```

---

## Async Testing Patterns

```typescript
// ✅ findBy for elements that appear async
const element = await screen.findByText(/loaded/i);

// ✅ waitFor for assertions
await waitFor(() => {
  expect(screen.getByText(/success/i)).toBeInTheDocument();
});

// ✅ ONE assertion per waitFor
await waitFor(() => expect(mockFn).toHaveBeenCalled());
await waitFor(() => expect(screen.getByText(/done/i)).toBeVisible());

// ❌ NEVER multiple assertions in waitFor
await waitFor(() => {
  expect(mockFn).toHaveBeenCalled();
  expect(screen.getByText(/done/i)).toBeVisible(); // Slower failures
});
```

---

## Mocking

```typescript
// Basic mock
const handleClick = vi.fn();

// Mock with return value
const fetchUser = vi.fn().mockResolvedValue({ name: "Alice" });

// Clean up between tests — pick the right method:
afterEach(() => {
  vi.clearAllMocks();   // ✅ clears call history for vi.fn() AND vi.spyOn() mocks
  // vi.resetAllMocks() — also resets implementations to undefined (more aggressive)
  // vi.restoreAllMocks() — only restores vi.spyOn() originals; does NOT clear vi.fn() history
});
```

> **Prefer config-level cleanup** over `afterEach` — set `clearMocks: true` (or `mockReset: true`)
> in `vitest.config.ts` so cleanup happens automatically for every test file.

### vi.spyOn vs vi.mock

| Method | When to Use |
|--------|-------------|
| `vi.spyOn` | Observe without replacing (PREFERRED) |
| `vi.mock` | Replace entire module (use sparingly) |

### vi.mock hoisting trap (most common Vitest footgun)

`vi.mock(path, factory)` is **hoisted to the top of the file** before any imports are resolved.
This means the factory function CANNOT reference variables defined in module scope — they will
be `undefined` at the time the factory runs.

```typescript
// WRONG — moduleVar is undefined when the factory executes (it's hoisted above the import)
const moduleVar = { value: 42 }
vi.mock('./myModule', () => ({
  doThing: () => moduleVar.value, // ❌ moduleVar is undefined here
}))

// CORRECT — use vi.hoisted() for values shared between the factory and test scope
const { moduleVar } = vi.hoisted(() => ({ moduleVar: { value: 42 } }))
vi.mock('./myModule', () => ({
  doThing: () => moduleVar.value, // ✅ hoisted together with the mock
}))
```

---

## Common Matchers

```typescript
// Presence
expect(element).toBeInTheDocument();
expect(element).toBeVisible();

// State
expect(button).toBeDisabled();
expect(input).toHaveValue("text");
expect(checkbox).toBeChecked();

// Content
expect(element).toHaveTextContent(/hello/i);
expect(element).toHaveAttribute("href", "/home");

// Functions
expect(fn).toHaveBeenCalledWith(arg1, arg2);
expect(fn).toHaveBeenCalledTimes(2);
```

---

## Hook Testing

```typescript
import { renderHook, act } from "@testing-library/react";

it("should increment counter", () => {
  const { result } = renderHook(() => useCounter(0));

  act(() => {
    result.current.increment();
  });

  expect(result.current.count).toBe(1);
});
```

---

## What NOT to Test

```typescript
// ❌ Internal state
expect(component.state.isLoading).toBe(true);

// ❌ Third-party libraries
expect(axios.get).toHaveBeenCalled();

// ❌ Static content (unless conditional)
expect(screen.getByText("Welcome")).toBeInTheDocument();

// ✅ User-visible behavior
expect(screen.getByRole("button")).toBeDisabled();
```

---

## File Organization

```text
components/
├── Button/
│   ├── Button.tsx
│   ├── Button.test.tsx    # Co-located
│   └── index.ts
hooks/
├── useCounter/
│   ├── useCounter.ts
│   └── useCounter.test.ts
```

---

## Browser Mode (Vitest 3.x)

Run component tests in a **real browser** instead of jsdom/happy-dom, using Playwright or WebdriverIO as the provider.

```typescript
// vitest.config.ts
import { defineConfig } from 'vitest/config'
import { playwright } from '@vitest/browser-playwright'

export default defineConfig({
  test: {
    browser: {
      provider: playwright(),
      enabled: true,
      instances: [{ browser: 'chromium' }],
    },
  },
})
```

**Use Browser Mode when:**
- Tests depend on real CSS rendering, layout, or browser APIs not available in jsdom (e.g., `ResizeObserver`, `IntersectionObserver`, canvas).
- Component behaviour is sensitive to actual DOM implementation differences.

**Use jsdom/happy-dom (default) when:**
- Testing logic, event handling, and rendering outcomes that don't require a real browser engine — faster and CI-friendly without browser binaries.

> Ref: [vitest.dev — Browser Mode](https://vitest.dev/guide/browser/)

## Commands

```bash
pnpm test                    # Watch mode
pnpm test:run               # Single run
pnpm test:coverage          # With coverage
pnpm test Button            # Filter by name
```
