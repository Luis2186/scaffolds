# Transport Security, Security Headers, CORS & Antiforgery (CSRF)

## HTTPS & HSTS

Wire in `Program.cs` (cross-ref: **vsa-api** for full middleware order):

```csharp
app.UseHttpsRedirection();
app.UseHsts();
```

Configure HSTS options:
```csharp
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
    options.Preload = true; // only after registering at hstspreload.org
});
```

**Rules**:
- Never disable HTTPS redirect in production.
- HSTS `max-age` should be at least 1 year for production domains.
- Register at [hstspreload.org](https://hstspreload.org) to protect first-time visitors against downgrade attacks.
- Use TLS 1.2+ only; configure via OS/server level (IIS Crypto, Nginx, Kestrel TLS options).

## Security Headers

Recommended middleware-level headers (use `NWebSec`, a custom middleware, or direct `Response.Headers`):

| Header | Recommended value | Purpose |
|--------|------------------|---------|
| `Content-Security-Policy` | `default-src 'self'; frame-ancestors 'none'` (extend per app) | XSS mitigation |
| `X-Content-Type-Options` | `nosniff` | Prevent MIME sniffing |
| `X-Frame-Options` | `DENY` (superseded by CSP `frame-ancestors`) | Clickjacking |
| `Referrer-Policy` | `no-referrer` or `strict-origin-when-cross-origin` | Referrer leakage |
| `Permissions-Policy` | `geolocation=(), camera=(), microphone=()` | Feature gating |
| `X-XSS-Protection` | `0` (disable — browsers ignore or misuse it) | Legacy |

Remove disclosure headers:
- `Server` — configure Kestrel: `builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false)`
- `X-Powered-By` — remove via IIS `customHeaders` / response middleware
- `X-AspNet-Version` — `<httpRuntime enableVersionHeader="false"/>` (Framework) or middleware

Custom middleware example:
```csharp
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    ctx.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; frame-ancestors 'none'; object-src 'none'";
    await next();
});
```

Cross-ref: **vsa-api** for the full middleware pipeline and Problem Details.

## CORS

- Define explicit policies — never use `AllowAnyOrigin()` with `AllowCredentials()` (invalid combination, throws at startup in .NET 6+).
- Allowlist specific origins:

```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
        policy.WithOrigins("https://app.example.com")
              .WithMethods("GET", "POST")
              .WithHeaders("Content-Type", "Authorization")
              .AllowCredentials());
});
```

- Apply narrowly: `[EnableCors("FrontendPolicy")]` on specific controllers, or `app.UseCors("FrontendPolicy")` before routing but after HTTPS redirect.
- Never use `SetIsOriginAllowed(_ => true)` in production.

## Antiforgery (CSRF Protection)

**Applies to**: cookie-authenticated, state-changing requests (POST/PUT/PATCH/DELETE). JSON APIs with `Bearer` token auth are not vulnerable to CSRF and should use `[IgnoreAntiforgeryToken]`.

### Global Setup (ASP.NET Core MVC)

```csharp
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});
```

This protects all POST/PUT/PATCH/DELETE by default. Opt out per endpoint only when justified:
```csharp
[IgnoreAntiforgeryToken] // e.g., webhook receiver with HMAC validation instead
public IActionResult WebhookReceiver() { ... }
```

### Razor Forms

Tag helpers inject the token automatically when `method="post"` and `@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers` is active. Explicit injection if needed:
```cshtml
@inject Microsoft.AspNetCore.Antiforgery.IAntiforgery Antiforgery
@{ var tokens = Antiforgery.GetAndStoreTokens(Context); }
<input name="__RequestVerificationToken" type="hidden" value="@tokens.RequestToken" />
```

### AJAX / Fetch

Read the token from meta tag and send as header:
```html
<meta name="csrf-token" content="@Antiforgery.GetAndStoreTokens(Context).RequestToken" />
```
```javascript
const token = document.querySelector('meta[name="csrf-token"]').content;
fetch('/api/action', {
    method: 'POST',
    headers: { 'RequestVerificationToken': token },
    body: JSON.stringify(payload)
});
```

Configure antiforgery to accept the header:
```csharp
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});
```

### Cookie Security

Auth and antiforgery cookies must be:
```csharp
options.Cookie.HttpOnly = true;
options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
options.Cookie.SameSite = SameSiteMode.Strict; // or Lax for OAuth flows
```
