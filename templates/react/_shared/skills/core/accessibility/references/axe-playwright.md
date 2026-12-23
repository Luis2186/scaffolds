# axe in Playwright

`@axe-core/playwright` is already a devDependency of both templates. With no options, axe runs every rule it enables by default (WCAG A/AA and best practices), except the experimental ones. Its WCAG 2.2 rules, such as `target-size` (2.5.8), are **disabled by default**, so turn them on explicitly. Do not narrow the run with `withTags`: that drops the best-practice rules.

```ts
const { violations } = await new AxeBuilder({ page })
  .options({ rules: { "target-size": { enabled: true } } })
  .analyze();
expect(violations).toEqual([]);
```

The template tests in `e2e/pages.spec.ts` already do this; copy that call for new pages.

- Scope with `.include("main")`/`.exclude(...)` only for third-party widgets, with a comment.
- Test states, not only first paint: open the dialog, trigger the error, then run axe.
- Dark mode and mobile viewport: run the check again in each project.
- axe finds roughly a part of the issues; keyboard order, focus management and screen-reader output stay manual.

## SPA focus on navigation (react-router)

```tsx
function RouteFocus() {
  const location = useLocation();
  useEffect(() => {
    document.querySelector<HTMLElement>("h1")?.focus();
  }, [location.pathname]);
  return null;
}
```

Give the `h1` `tabIndex={-1}`. Set the title per route (`<title>` element in React 19 or `handle` + effect). Next.js moves focus to the new page itself; still set a unique `title` via metadata.

## Dialog

```tsx
const ref = useRef<HTMLDialogElement>(null);
<button type="button" onClick={() => ref.current?.showModal()}>Open</button>
<dialog ref={ref} aria-labelledby="t"><h2 id="t">Title</h2>
  <button type="button" onClick={() => ref.current?.close()}>Close</button></dialog>
```

`showModal()` traps focus, closes on Esc and restores focus to the opener.

## Form error

Link the message with `aria-describedby`, set `aria-invalid`, and move focus to the first invalid field on submit.
