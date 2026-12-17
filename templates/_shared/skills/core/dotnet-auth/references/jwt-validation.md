# JWT Validation — ASP.NET Core

## AddJwtBearer Setup

```csharp
// Program.cs
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Auth:Issuer"],
        ValidAudience = builder.Configuration["Auth:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(builder.Configuration["Auth:Key"]!)),
        // Tighten clock skew for short-lived tokens
        ClockSkew = TimeSpan.FromSeconds(30)
    };
    // In .NET 8+ UseSecurityTokenValidators already defaults to false and TokenHandlers
    // is pre-populated with JsonWebTokenHandler — no explicit set needed.
    // To pin the modern handler explicitly (e.g. to guard against future opt-in changes):
    options.TokenHandlers.Clear();
    options.TokenHandlers.Add(new JsonWebTokenHandler());
});
```

All four `Validate*` flags MUST be `true`. Omitting any one of them is a security hole.

---

## TokenValidationParameters Reference

| Parameter | Why it matters |
|---|---|
| `ValidateIssuer` | Prevents tokens issued by an attacker's server |
| `ValidateAudience` | Prevents token confusion across services |
| `ValidateLifetime` | Enforces expiry — do not disable |
| `ValidateIssuerSigningKey` | Verifies the signature; without this a forged token passes |
| `ClockSkew` | Default is 5 min — reduce to 30 s for short-lived tokens |

---

## JsonWebTokenHandler (current, preferred)

`JsonWebTokenHandler` is the modern, async-first handler introduced in .NET 6+. It is
faster and does not require casting to `JwtSecurityToken`. **Never use the legacy
`JwtSecurityTokenHandler` for validation.**

> **Breaking change vs `JwtSecurityTokenHandler`:** The legacy handler remaps JWT claim
> names to `ClaimTypes.*` constants (`sub` → `ClaimTypes.NameIdentifier`, `role` →
> `ClaimTypes.Role`). `JsonWebTokenHandler` does **not** remap — it preserves raw JWT
> claim names. Code that reads `ClaimTypes.NameIdentifier` silently gets `null` after
> migration, breaking `User.Identity.Name` and `User.IsInRole()`.
>
> **Fix options (choose one):**
> 1. Read raw claim names (`"sub"`, `"role"`) directly — preferred; aligns code with JWT spec.
> 2. Set `TokenValidationParameters.NameClaimType = "sub"` and `RoleClaimType = "role"` to
>    restore `User.Identity.Name` and `IsInRole()` behaviour without changing call sites.
> 3. Set `options.MapInboundClaims = true` on `JwtBearerOptions` to restore the legacy
>    `JwtSecurityTokenHandler` claim-name mapping (`sub` → `ClaimTypes.NameIdentifier`, etc.).
>    Use this only when migrating a large codebase that relies heavily on `ClaimTypes.*` constants
>    and changing every call site is impractical.

Validate a token manually (e.g., during refresh — skip lifetime check):

```csharp
// Inject TokenValidationParameters as singleton from DI
private static async Task<ClaimsPrincipal?> GetPrincipalFromExpiredTokenAsync(
    string token,
    TokenValidationParameters parameters)
{
    var handler = new JsonWebTokenHandler();

    var validationParams = parameters.Clone();
    validationParams.ValidateLifetime = false; // expired token is OK during refresh

    var result = await handler.ValidateTokenAsync(token, validationParams);
    return result.IsValid ? new ClaimsPrincipal(result.ClaimsIdentity) : null;
}
```

Check the algorithm explicitly to reject `alg: none` attacks:

```csharp
if (result.SecurityToken is not JsonWebToken jwt ||
    !jwt.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.OrdinalIgnoreCase))
{
    return null;
}
```

---

## OIDC Authority-Based Validation (External IdP)

When the app validates tokens issued by an external IdP (Entra ID, Auth0, Keycloak),
let the middleware discover keys automatically via the authority metadata endpoint.
You do NOT issue tokens — you only validate them.

```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // The middleware fetches JWKS from {Authority}/.well-known/openid-configuration
        options.Authority = builder.Configuration["Auth:Authority"];
        options.Audience = builder.Configuration["Auth:Audience"];
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });
```

Do NOT hardcode a `ValidIssuer` when using an authority — the middleware resolves it from metadata.

---

## Common Pitfalls

| Pitfall | Fix |
|---|---|
| `ClockSkew = TimeSpan.Zero` with distributed clocks | Use 30 s, not zero; clocks may drift |
| Missing `ValidateAudience` | A token meant for service B is accepted by service A |
| `JwtSecurityTokenHandler` still in code | Replace with `JsonWebTokenHandler` |
| `DateTime.Now` in `expires` | Use `DateTime.UtcNow` — `.Now` applies local timezone offset |
| Signing key from `appsettings.json` in production | Move to Azure Key Vault / AWS Secrets Manager / environment variable |
| `ValidateLifetime = false` always | Only disable during refresh token validation, never globally |
