---
name: frontend-security
description: "Trigger: XSS, CSP, nonce, token storage, localStorage, cookie, CSRF, BFF, dangerouslySetInnerHTML, open redirect, VITE_/NEXT_PUBLIC_. Browser-side security for React SPA and Next.js against a .NET API."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Activation Contract

- Rendering untrusted HTML, building URLs or redirects from input, or editing the CSP.
- Choosing where a login session or token lives, or adding an API call that authenticates.
- Adding an environment variable, a third-party script or an iframe.

Supply chain is `pnpm-security`. The server side of cookies, JWT, CORS and antiforgery is `dotnet-auth` and `dotnet-security`.

## Hard Rules

- Never store an access or refresh token in `localStorage`, `sessionStorage` or a readable cookie: any XSS reads it.
- Session goes in a `Secure`, `HttpOnly`, `SameSite` cookie set by the server (BFF or same-site API), or an access token held in memory only.
- Never put a secret in code or env: `VITE_*` and `NEXT_PUBLIC_*` are public in the bundle.
- Never `dangerouslySetInnerHTML`, `innerHTML` or `eval` with untrusted data. If HTML is required, sanitize with DOMPurify first.
- Never turn a user value into `href`, `src` or `window.location` without allowing only `https:`, `http:` or `mailto:`.
- A return URL after login must resolve to the app's own origin: parse it with `new URL(value, window.location.origin)` and compare origins (`safeReturnPath` in `references/xss-csp.md`). A text check alone (`startsWith`, a regex) is not enough: browsers drop tabs and line breaks and read `\` as `/`.
- Never `unsafe-inline` or `unsafe-eval` in production `script-src`. Do not weaken the CSP to fix a blocked script: fix the script.
- When a cookie authenticates, every state-changing request carries a CSRF defense (see references). `SameSite` alone is not enough.
- Parse every API response with Zod; never trust its shape.
- Never put a token, password or PII in a URL, log or error report.

## Decision Gates

| Situation | Action |
|---|---|
| SPA with a login against the .NET API | Same-site API or BFF with cookie session; no token in JS |
| Third-party API needs a bearer token in the browser | Token in memory, short life, rotating refresh via cookie; accept the XSS risk |
| SPA CSP change | Edit `nginx/headers.conf`; API origin goes in `connect-src` only |
| Next CSP change | Edit `src/proxy.ts` (nonce per request, pages render dynamically); static headers stay in `next.config.ts` |
| User-authored rich text | DOMPurify, then render; add Trusted Types where supported |
| Third-party script | Own origin or SRI hash; nonce in Next; never a wildcard host |
| Cookie across subdomains | Do not rely on `SameSite`; add a custom-header or token check |

## Execution Steps

1. Name the asset (session, PII, payment) and where it lives in the browser; apply the gate.
2. Make the change; keep the CSP strict. After a CSP edit, run the e2e test: its console check fails on a blocked resource.
3. Add a Vitest test for every sanitizer, URL or redirect check; add an e2e check for the CSP header on a changed policy.
4. Review for the rules above before finishing.

## Output Contract

- The change, plus which gate applied and why.
- Tests for each guard added.
- Any residual risk (for example in-memory token exposure to XSS) stated in one line.

## References

- `references/tokens-and-session.md`: RFC 10017 recommendation, cookie flags, CSRF with the .NET API.
- `references/xss-csp.md`: sanitizing, URL checks, CSP for both templates, Trusted Types.
