# Selectors

Playwright's official priority: **role → label (form fields) → text → test id**. `getByLabel` is
the right tier for labeled inputs specifically, not a universal second choice.

```typescript
// 1. Interactive elements
page.getByRole("button", { name: "Submit" });
page.getByRole("link", { name: "Dashboard" });

// 2. Labeled form controls
page.getByLabel("Email");

// 3. Sparingly — visible static content
page.getByText("Invalid credentials");

// 4. Last resort — nothing above can reach it
page.getByTestId("date-picker");
```

## Never

```typescript
page.locator(".btn-primary");  // a class is styling, not identity
page.locator("#email");        // an id is an implementation detail
```

## Anchoring traps

A required field's label carries a trailing marker, so `/^código$/` will not match «Código *».
Anchor the start only: `/^código/i`. An over-anchored regex that finds nothing makes
`toHaveCount(0)` pass for the wrong reason.

Where two controls share a label, `{ exact: true }` disambiguates — «Desde» and «Hora desde» are
the same locator until it does.
