---
name: accessibility
description: "Trigger: accessibility, a11y, ARIA, WCAG, focus, keyboard, screen reader, dialog, modal, axe, contrast, tab order. Accessible React UI to WCAG 2.2 AA, verified with oxlint jsx-a11y and axe in Playwright."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Activation Contract

- Building or changing an interactive component, form, dialog, menu, tooltip or navigation.
- Adding a page or a route (focus and title on navigation).
- Writing or fixing an axe check, or a lint finding from `jsx-a11y/`.

Visual choices (color, type) are `ui-ux-design-pro`; the e2e tooling is `playwright`.

## Hard Rules

- CRITICAL: use the native element first: `button`, `a href`, `input` + `label`, `select`, `dialog`. ARIA only when no native element fits.
- CRITICAL: every interactive element has an accessible name (text, `aria-label`, `aria-labelledby` or a `label`). Placeholder is not a label.
- CRITICAL: never `aria-hidden` on or around a focusable element. Never `role` that contradicts the element. A custom widget needs role, name, state and keyboard support together.
- CRITICAL: everything works with the keyboard alone; no keyboard trap; no positive `tabindex` (only `0` or `-1`).
- CRITICAL: never remove the focus outline without a visible `:focus-visible` replacement. Focused element is not hidden by sticky UI (WCAG 2.4.11).
- IMPORTANT: modals use `<dialog>` with `showModal()` (focus trap, Esc, inert background); return focus to the opener on close.
- IMPORTANT: on SPA route change move focus to the page `h1` (or main) and update `document.title`; announce async results with `role="status"` or `aria-live="polite"`.
- IMPORTANT: pointer targets are at least 24x24 CSS px (2.5.8); tooltip content shown on hover also shows on focus, can be dismissed and hovered (1.4.13).
- IMPORTANT: never block paste or password managers on login fields (3.3.8); give inputs correct `type` and `autocomplete`.
- IMPORTANT: form errors name the field in text, link to it, and are not conveyed by color alone; set `lang` on `html`.
- SUGGESTION: respect `prefers-reduced-motion`; text resizes to 200% without loss.
- Never disable an axe rule or a `jsx-a11y` rule to pass; fix the markup.

## Decision Gates

| Need | Use |
|---|---|
| Action | `<button type="button">` |
| Navigation | `<a>` or router `Link` |
| Modal | `<dialog>` + `showModal()` |
| Disclosure, menu, tabs, combobox | Check the ARIA Authoring Practices pattern; use the full keyboard model or a tested headless library |
| Live update | `role="status"`; urgent only: `role="alert"` |
| Icon-only control | `aria-label` + `aria-hidden` on the icon |
| axe finding | Fix markup; never silence |

## Execution Steps

1. Write semantics first, style second. Run `pnpm lint` (`jsx-a11y/`).
2. Tab through the UI: order, visible focus, Esc, no trap. Test in Vitest by role and name (`getByRole`).
3. Add the page to `e2e/pages.spec.ts` and run axe with the default rules plus `target-size` (see `references/axe-playwright.md`).
4. For custom widgets and route changes, do a manual keyboard and screen-reader pass: automated checks cover only part of the criteria.

## Output Contract

- Findings grouped CRITICAL / IMPORTANT / SUGGESTION with file and fix, or the change itself.
- Tests: role/name queries plus an axe check for each new page.
- State what was not verified (manual screen reader).

## References

- `references/axe-playwright.md`: axe setup (default rules plus WCAG 2.2), scoping, SPA focus on navigation, dialog example.
