# Tokens and session

## What RFC 10017 says

RFC 10017 (BCP 212, "OAuth 2.0 for Browser-Based Applications", Aug 2026) ranks three architectures:

1. **BFF** (backend for frontend): a confidential server client holds the tokens, the browser has only a cookie session, and the BFF proxies API calls. Strongly recommended for business, sensitive or personal data.
2. **Token-mediating backend**: backend gets tokens, hands the access token to the browser. Evaluate BFF first.
3. **Browser-only public client**: all in the browser; exposed to every XSS and silent-flow attack. Needs authorization code + PKCE (MUST), refresh-token rotation or sender constraint, and a maximum lifetime.

BFF cookies: `Secure` and `HttpOnly` MUST; `SameSite=Strict`, `Path=/`, no `Domain`, `__Host-` prefix SHOULD. The BFF MUST implement CSRF defense; a custom request header SHOULD be required. A BFF limits token theft but not hijacking of a running page: prevent XSS first.

## Cookie flags (set by the .NET side)

`Secure; HttpOnly; SameSite=Lax|Strict; Path=/`, name with `__Host-` when possible. Frontend never reads the cookie; it sends `credentials: "include"` (cross-origin) or `"same-origin"` (default for same origin).

## CSRF with cookies

- Serve SPA and API under one site (same registrable domain) so `SameSite` helps; still add a layer:
- Send a custom header (for example `X-CSRF: 1`) on every non-GET request from one shared fetch wrapper; the API rejects requests without it and checks `Origin`/`Sec-Fetch-Site`.
- No state change on GET.
- Note: `dotnet-security` exempts JSON endpoints from antiforgery. That is safe only with bearer tokens; with cookie auth keep a check (header or token).

## Bearer in memory (only when no cookie option)

Keep the token in a module variable, never persisted; refresh through an `HttpOnly` refresh cookie; drop it on logout. A page reload re-runs the refresh. Rotation and reuse detection are server rules in `dotnet-auth`.

## Next.js

Prefer calling the API from server code (Route Handler, Server Component, Server Action) and keep the session cookie `HttpOnly`; never pass the token to a Client Component props (it ends in the HTML payload).
