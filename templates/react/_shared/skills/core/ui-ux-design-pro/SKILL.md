---
name: ui-ux-design-pro
description: "Trigger: UI/UX design, build/review/improve UI, choose colors, typography, layout, spacing, accessibility, components, dark mode, charts, animation. Apply priority-based design rules for web and mobile."
license: Apache-2.0
metadata:
  author: gentleman-programming
  version: "1.0"
---

# UI/UX Design Pro

Priority-based UI/UX design intelligence for web and mobile: 50+ styles, color
palettes, font pairings, product-type patterns, 99 UX guidelines, and chart types.
Self-contained markdown — no scripts or command execution.

## Activation Contract

Use when the task changes how a feature **looks, feels, moves, or is interacted with**:
- Designing pages or components (landing, dashboard, forms, tables, charts, modals).
- Choosing style, color systems, typography, spacing, or layout.
- Reviewing UI for accessibility, usability, or visual consistency.
- Implementing navigation, animation, responsive, or dark-mode behavior.

Skip for pure backend, API/DB-only, infra/DevOps, or non-visual work.

## Decision Gates

| Need | Action |
|------|--------|
| Full rule catalog (styles, palettes, §1–§10, anti-patterns) | Read `references/ui-ux-design-reference.md` |
| Quick quality pass | Apply priorities 1→3 (Accessibility, Touch, Performance) first |
| Persist design choices | Write `design-system/MASTER.md` + `design-system/pages/<page>.md` |

## Execution Steps

1. **Analyze** the request: product type, audience, style keywords, target stack.
2. **Assemble a design system** — read the reference and pick: pattern & style
   (priority 4), color & typography (§6), accessibility/touch/performance/layout
   baseline (priorities 1–3, 5). Collect each category's "Avoid" entries.
3. **Deep-dive** any uncertain dimension via the reference's topic sections.
4. **Validate** before delivery against §1–§3 (CRITICAL + HIGH) and reduced-motion.

## Output Contract

Produce a short design-system summary (pattern, style, colors, typography, effects,
anti-patterns) before writing UI code, then implement against it.

## References

- `references/ui-ux-design-reference.md` — full priority-based rule catalog.
