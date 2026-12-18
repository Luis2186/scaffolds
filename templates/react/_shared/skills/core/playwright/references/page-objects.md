# Page Objects

Every page extends `BasePage`. See `assets/base-page.template.ts` and
`assets/page-object.template.ts` for the shapes.

## Reuse before creating

Check the test folder for an existing page object first. A flow that spans pages imports each one;
it never re-implements another page's method.

```typescript
const signUpPage = new SignUpPage(page);
const signInPage = new SignInPage(page);   // reuse
await homePage.signOut();                  // reuse the method, do not copy it
```

A `SignUpPage.logout()` beside `HomePage.logout()` is a defect: two producers of one behaviour.

## Where shared code goes

| Kind | Home |
|---|---|
| Navigation helpers used by several pages | `BasePage` |
| Common UI interactions (notifications, modals, theme) | `BasePage` |
| Verification patterns repeated across pages | `BasePage` |
| Test data generation | `helpers.ts` |
| Setup/teardown and API seeding | `helpers.ts` |
| Custom assertions | `helpers.ts` |

## Waiting

Playwright auto-waits before every action. Do not add `waitForLoadState("networkidle")` — the
Playwright docs discourage it as unreliable. `waitForSelector` is likewise discouraged in favour of
web-first assertions:

```typescript
await expect(page.locator('[role="status"]')).toBeVisible();
```
