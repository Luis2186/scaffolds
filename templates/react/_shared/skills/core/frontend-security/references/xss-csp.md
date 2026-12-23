# XSS and CSP

## Rendering
React escapes text. The risks are `dangerouslySetInnerHTML`, `href`/`src` from data, and non-React sinks (`innerHTML`, `document.write`, `eval`, `new Function`, `setTimeout(string)`).

```ts
import DOMPurify from "dompurify";
const clean: string = DOMPurify.sanitize(dirty); // then dangerouslySetInnerHTML={{ __html: clean }}
```

Safe URL check:

```ts
export function safeHref(value: string): string {
  const url = new URL(value, window.location.origin);
  const allowed = ["https:", "http:", "mailto:"];
  return allowed.includes(url.protocol) ? url.href : "#";
}
// Parse instead of matching text: browsers drop tabs and line breaks and read a backslash as "/",
// so "/\evil.example" or "/<tab>/evil.example" lead to another origin. Dot segments can also
// normalize "/.//evil.example" to the path "//evil.example", so the rebuilt path is checked too.
export function safeReturnPath(value: string | null): string {
  if (value === null || !value.startsWith("/")) return "/";
  const url = new URL(value, window.location.origin);
  const path = `${url.pathname}${url.search}${url.hash}`;
  return url.origin === window.location.origin && !path.startsWith("//") ? path : "/";
}
```

## SPA CSP (`nginx/headers.conf`)
Template policy is strict: `script-src 'self'`, `style-src 'self'`, `object-src 'none'`, `frame-ancestors 'none'`. The build emits no inline script. Add the API origin to `connect-src` only. Every `location` must include the file (nginx drops inherited `add_header`s otherwise).

## Next CSP (`src/proxy.ts`)
Nonce per request, `script-src 'self' 'nonce-...' 'strict-dynamic'`, dev adds `'unsafe-eval'`. `style-src 'self'` blocks inline `<style>`; `style-src-attr 'unsafe-inline'` allows only style attributes, which `next/image` and a server-rendered `style` prop need and which cannot carry a nonce. Dev also allows inline `<style>`, so check style changes against the production build. Nonces force dynamic rendering (no static optimization, no PPR). Static alternative: experimental SRI (`experimental.sri`) with a hash-based CSP. Read the nonce in a Server Component with `(await headers()).get("x-nonce")` and pass it to `<Script nonce>`.

## Trusted Types
Where supported, add `require-trusted-types-for 'script'` in report-only first, then enforce. DOMPurify can return TrustedHTML (`RETURN_TRUSTED_TYPE`).

## Test
Playwright already fails on console errors; a blocked script shows there. Assert headers: `expect(response.headers()["content-security-policy"]).toContain("object-src 'none'")`.
