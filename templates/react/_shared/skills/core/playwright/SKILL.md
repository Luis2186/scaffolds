---
name: playwright
description: "Trigger: E2E test, Playwright, spec, Page Object, selector, flaky e2e, worker count. Playwright E2E conventions."
license: Apache-2.0
metadata:
  author: gentleman-programming
  version: "2.0"
---

## Activation Contract

- Writing or changing a Playwright spec, page object, or fixture.
- Choosing a selector, or a spec's file and folder placement.
- Diagnosing a flaky, hanging, or order-dependent e2e suite.
- Deciding worker count, projects, or what must run alone.

## Hard Rules

- With Playwright MCP available, explore the real page BEFORE writing. Never invent a selector.
- Selector priority: role → label → text → test id. NEVER a CSS class or id. [selectors](references/selectors.md)
- ONE spec file per page or flow — never split by category.
- Never `waitForLoadState("networkidle")` or `waitForSelector`. Use web-first assertions.
- **Every wait needs a failure path.** A `waitForURL` after an action that can be rejected hangs to the timeout and reports nothing.
- **A spec asserts on its own data**, never a shop-wide total. Check-then-create on a fixed shared key is the same defect.
- Reuse an existing page object; never re-implement another page's method.
- Every test carries four tags: priority, type, feature, test id.
- Worker count is MEASURED, not chosen: three runs per setting. [parallelism](references/parallelism-and-flakiness.md)

## Decision Gates

| Situation | Action |
|---|---|
| "a test", "one test", "add a test" | ONE `test()` in the existing spec |
| "test suite", "all tests", "comprehensive" | Full suite for the page |
| Scope still ambiguous | Ask, then stop |
| Behaviour shared by pages / data + seeding | `BasePage` / `helpers.ts`. [page-objects](references/page-objects.md) |
| Spec asserts on state others mutate | Own project: `workers: 1`, chained by `dependencies` |
| Suite is slow | [parallelism](references/parallelism-and-flakiness.md) — measure before serializing |

## Execution Steps

1. Explore over MCP; record the real roles and labels.
2. Locate the existing page object, or create one from `assets/page-object.template.ts`.
3. Write the spec from `assets/spec.template.ts` — AAA, tagged, asserting the critical outcome.
4. Document the case in `{page-name}.md`. [test-documentation](references/test-documentation.md)
5. Run it twice. A spec that passes only sometimes is not done.

## Output Contract

- `{page-name}.spec.ts`, `{page-name}-page.ts`, `{page-name}.md` — no extra spec files.
- Selectors traceable to a real snapshot, not to guesswork.
- Any new serialization justified by a measurement, in a comment next to it.

## References

- [Selectors](references/selectors.md)
- [Page objects](references/page-objects.md)
- [Parallelism and flakiness](references/parallelism-and-flakiness.md)
- [Test documentation](references/test-documentation.md)
