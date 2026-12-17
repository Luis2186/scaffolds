---
name: dotnet-security
description: "Trigger: security, OWASP, secure coding, SQL injection, XSS, CSRF, secrets, data protection, encryption, deserialization, vulnerability scan, SSRF, mass assignment. Secure .NET / ASP.NET Core conventions."
license: MIT
metadata:
  author: community-adapted
  version: "1.0"
---

## Activation Contract

Activate when the task involves: threat modeling, security review, injection prevention, output encoding, antiforgery, secrets/keys, cryptography, deserialization safety, security headers, SSRF, mass assignment, dependency scanning, or any OWASP Top 10 concern in a .NET / ASP.NET Core context.

Do NOT duplicate guidance already owned by sibling skills:
- **dotnet-auth** — authentication, authorization, JWT, OAuth, password hashing, Identity config
- **dotnet-validation** — FluentValidation, input validation rules
- **vsa-api** — security headers middleware, rate limiting, Problem Details, HTTPS/HSTS middleware wiring
- **dotnet-ef / dotnet-dapper** — parameterized queries, ORM usage
- **dotnet-logging** — PII/secret redaction in logs

Cross-reference those skills; never copy their content here.

## Hard Rules

1. **Parameterize ALL data access** — never concatenate user input into SQL, LDAP, or OS commands. Use EF Core, Dapper with parameters, or `SqlCommand` with `SqlParameter`. → see `dotnet-ef`, `dotnet-dapper`.
2. **Validate at every trust boundary** — use allowlists, not denylists. Reject unknown values. → see `dotnet-validation`.
3. **Encode output for context** — HTML (`HtmlEncoder`), JavaScript (`JavaScriptEncoder`), URL (`UrlEncoder`) via `System.Text.Encodings.Web`. Set a `Content-Security-Policy` header. Never use `@Html.Raw()` with untrusted data.
4. **Bind only explicit DTOs** — never bind domain entities directly to controller actions (mass assignment/over-posting). Declare `[Bind]` or use dedicated request models.
5. **Secrets never in source code or source-controlled config** — use `dotnet user-secrets` (dev) and a vault / environment variables (prod). Never commit `appsettings.*.json` secrets.
6. **HTTPS + HSTS always** — `app.UseHttpsRedirection()` + `app.UseHsts()`. → see `vsa-api`.
7. **Set security headers** — CSP, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` (or `frame-ancestors`), `Referrer-Policy: no-referrer`. → see `vsa-api`.
8. **Antiforgery on state-changing cookie-auth requests** — `AutoValidateAntiforgeryTokenAttribute` globally; exempt JSON API endpoints via `[IgnoreAntiforgeryToken]`.
9. **Never use `BinaryFormatter`** — in .NET 9 its implementation always throws (APIs remain as obsolete stubs); it is effectively removed. Use `System.Text.Json` or `XmlSerializer` / `DataContractSerializer`. Never deserialize untrusted input without schema validation.
10. **Use ASP.NET Core Identity for password hashing** (PBKDF2-HMAC-SHA256, 100,000 iterations, per-user salt — default since Identity v3 on .NET 6+) or `BCrypt.Net`. If you must hash manually (no Identity), match that work factor — never a low iteration count, plain SHA/MD5, or custom algorithm. → see `dotnet-auth`.
10a. **ASP.NET Core Output Cache does NOT cache requests that carry an `Authorization` header by default.** Do not configure the Output Cache to bypass this protection unless you explicitly scope cache entries per-user. Caching authenticated responses without per-user isolation leaks data across users.
11. **Use the Data Protection API** for at-rest tokens/cookies — never hand-rolled AES without authenticated encryption (use `AesGcm` with random nonce if raw crypto is required).
12. **Validate and restrict outbound URLs** — use `Uri.CheckHostName()` + scheme + domain allowlist to prevent SSRF. Never forward raw HTTP responses to the client.
13. **Never leak stack traces** — return Problem Details (`application/problem+json`) with generic messages in production. → see `vsa-api`.
14. **Scan dependencies** — run `dotnet list package --vulnerable` in CI, enable NuGet audit (`<NuGetAudit>true</NuGetAudit>`), configure Dependabot.
15. **Least privilege** — DB users get only needed permissions; file system paths scoped to app; Identity roles/policies over role strings.

## Decision Gates

| Threat | Mitigation | Reference |
|--------|-----------|-----------|
| SQLi / command injection | Parameterize; use ORM | `references/injection-xss-validation.md` |
| XSS | Output-encode per context; CSP | `references/injection-xss-validation.md` |
| Mass assignment | Explicit DTOs; `[Bind]` | `references/injection-xss-validation.md` |
| File upload abuse | Validate MIME+extension; size limit; store outside webroot | `references/injection-xss-validation.md` |
| CSRF | `AutoValidateAntiforgeryTokenAttribute` | `references/transport-headers-csrf.md` |
| Secrets in config | User Secrets / vault / env vars | `references/secrets-crypto-dataprotection.md` |
| Weak crypto / hashing | Data Protection API; PBKDF2; AesGcm | `references/secrets-crypto-dataprotection.md` |
| Insecure deserialization | System.Text.Json; no BinaryFormatter | `references/deserialization-ssrf-dependencies.md` |
| SSRF | URL allowlist; no redirect-follow | `references/deserialization-ssrf-dependencies.md` |
| Missing security headers | Middleware pipeline hardening | `references/transport-headers-csrf.md` |
| Vulnerable packages | `dotnet list package --vulnerable`; NuGet audit | `references/deserialization-ssrf-dependencies.md` |
| OWASP Top 10 mapping | Full threat → .NET mitigation table | `references/owasp-top10-dotnet.md` |
| Common anti-patterns | Breach-based checklist (AP-* ids) | `references/anti-patterns.md` |

## Execution Steps — Secure-by-Default Checklist

When reviewing or implementing a .NET feature, verify each gate:

- [ ] No string-concatenated queries — parameterized or ORM only
- [ ] Input validated by allowlist at trust boundary entry points
- [ ] Output HTML/JS/URL encoded per rendering context; CSP header set
- [ ] Request model (DTO) used — no entity bound directly to action
- [ ] No secrets in `appsettings.json` or committed config
- [ ] `UseHttpsRedirection` + `UseHsts` in pipeline
- [ ] Security headers middleware configured (CSP, nosniff, frame-ancestors, Referrer-Policy)
- [ ] Antiforgery global filter registered; AJAX attaches token
- [ ] No `BinaryFormatter`; deserialization uses `System.Text.Json` with schema
- [ ] Passwords via Identity/PBKDF2 or BCrypt — no custom hash
- [ ] At-rest tokens via Data Protection API
- [ ] Outbound URLs validated against allowlist before fetch
- [ ] Production errors → Problem Details; no stack traces exposed
- [ ] `dotnet list package --vulnerable` clean; `<NuGetAudit>true</NuGetAudit>` in csproj
- [ ] DB and file-system permissions at minimum required level
- [ ] Unvalidated redirects use `Url.IsLocalUrl()` or allowlist

## Output Contract

When generating security-related code or reviews:
- State which threat each measure addresses.
- Cross-reference the owning sibling skill when touching auth/validation/logging/API.
- Emit only production-safe patterns (no debug flags, no stack traces, no secrets).
- Flag any deviation from Hard Rules as a `[SECURITY RISK]` annotation.

## References

- `references/owasp-top10-dotnet.md` — OWASP Top 10 (2021) mapped to .NET mitigations
- `references/injection-xss-validation.md` — SQLi, XSS, mass assignment, file upload
- `references/secrets-crypto-dataprotection.md` — secrets, Data Protection API, encryption
- `references/transport-headers-csrf.md` — HTTPS/HSTS, headers, CORS, antiforgery
- `references/deserialization-ssrf-dependencies.md` — deserialization, SSRF, dependency scanning
- `references/anti-patterns.md` — breach-based .NET security anti-patterns (AP-* identifiers)

---

> **Attribution**: Content adapted from the [OWASP DotNet Security Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/DotNet_Security_Cheat_Sheet.html) (CC BY-SA 4.0) and the [OWASP Top 10 (2021)](https://owasp.org/Top10/) (CC BY-SA 4.0). Adapted for LLM-first skill format; not a verbatim copy.
