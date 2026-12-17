# OWASP Top 10 (2021) — .NET / ASP.NET Core Mitigations

Each entry: threat → concrete .NET countermeasures.

---

## A01 — Broken Access Control

- Enforce authorization on every endpoint: `[Authorize]`, `[Authorize(Policy = "...")]`, or `RequireAuthorization()` on route groups.
- Validate resource ownership before returning data — compare `resource.OwnerId` to the authenticated user's claim; never trust the client's supplied ID alone (IDOR prevention).
- Use `Url.IsLocalUrl()` for redirect targets; reject external URLs unless on an explicit allowlist.
- Apply `[Bind("Field1,Field2")]` or dedicated DTOs to prevent mass assignment → see `injection-xss-validation.md`.
- Cross-ref: **dotnet-auth** for role/policy setup.

## A02 — Cryptographic Failures

- HTTPS everywhere + HSTS (`app.UseHsts()`). Cross-ref: **vsa-api**.
- Use `AesGcm` (authenticated encryption) for symmetric at-rest crypto; generate a unique random nonce per operation with `RandomNumberGenerator.Fill(nonce)`.
- Use the **Data Protection API** (`IDataProtector`) for tokens, cookies, and short-lived secrets — never hand-rolled AES-CBC without MAC.
- Never use MD5/SHA-1 alone for passwords — use PBKDF2 (ASP.NET Core Identity) or BCrypt. Cross-ref: **dotnet-auth**.
- SQL Server Always Encrypted for column-level at-rest protection where warranted.
- Cross-ref: **secrets-crypto-dataprotection.md**.

## A03 — Injection

- SQLi: parameterized queries / EF Core / Dapper with `@param` syntax — never string concatenation. Cross-ref: **dotnet-ef**, **dotnet-dapper**.
- OS command injection: validate inputs with `IPAddress.TryParse`, `Uri.TryCreate`, enums, or allowlists before passing to `Process.Start`.
- LDAP injection: escape per LDAP spec; prefer directory SDK abstractions.
- Cross-ref: **injection-xss-validation.md**.

## A04 — Insecure Design

- Threat-model features before implementation (STRIDE).
- Rate-limit sensitive endpoints (login, registration, password reset). Cross-ref: **vsa-api**.
- Use consistent error messages to prevent account enumeration ("username or password incorrect").
- Enforce lockout: `options.Lockout.MaxFailedAccessAttempts = 3`. Cross-ref: **dotnet-auth**.

## A05 — Security Misconfiguration

- Disable debug/trace in production (`ASPNETCORE_ENVIRONMENT=Production`; never ship `launchSettings.json` env vars to prod).
- Remove version disclosure headers (`X-Powered-By`, `Server`, `X-AspNet-Version`).
- Apply security headers (CSP, X-Content-Type-Options, X-Frame-Options). Cross-ref: **transport-headers-csrf.md**, **vsa-api**.
- Review all default credentials and remove them before deployment.
- Never enable `AllowAnonymous` globally without intentional audit.

## A06 — Vulnerable and Outdated Components

- `dotnet list package --vulnerable` — run in CI; block on high/critical.
- Enable NuGet audit in project file: `<NuGetAudit>true</NuGetAudit>` / `<NuGetAuditMode>all</NuGetAuditMode>`.
- Subscribe to GitHub Security Advisories for `dotnet/aspnetcore` and `dotnet/runtime`.
- Automate with Dependabot or similar SCA tool.
- Cross-ref: **deserialization-ssrf-dependencies.md**.

## A07 — Identification and Authentication Failures

- Use ASP.NET Core Identity (PBKDF2 + per-user salt by default).
- Enforce MFA on privileged accounts.
- Implement account lockout and brute-force throttling.
- Set `HttpOnly`, `Secure`, `SameSite=Strict` on auth cookies.
- Cross-ref: **dotnet-auth**.

## A08 — Software and Data Integrity Failures

- Never use `BinaryFormatter` (removed in .NET 9, CVE history). Use `System.Text.Json` or `DataContractSerializer`.
- Validate all deserialized data against a known schema before processing.
- Enable NuGet package signature verification in `NuGet.Config`.
- Cross-ref: **deserialization-ssrf-dependencies.md**.

## A09 — Security Logging and Monitoring Failures

- Log auth events (login success/failure), access control decisions, and validation failures with user context and timestamp.
- Use `ILogger<T>` (structured logging) — never `Console.WriteLine` in production.
- Never log passwords, tokens, PII, or connection strings. Cross-ref: **dotnet-logging**.
- Route exceptions to a centralized handler (`app.UseExceptionHandler`); return Problem Details — never raw stack traces.

## A10 — Server-Side Request Forgery (SSRF)

- Validate scheme (https only) + domain against an allowlist before making outbound requests.
- Use `Uri.CheckHostName()` + `IPAddress.TryParse()` to block private/loopback ranges.
- Never follow HTTP redirects in server-initiated requests.
- Never forward raw upstream responses to the client.
- Cross-ref: **deserialization-ssrf-dependencies.md**.
