# Refresh Tokens — Flow, Rotation, and Revocation

## Overview

Two-token model: a short-lived **access token** (5–15 min) and a long-lived **refresh
token** (days to weeks). The refresh token's sole purpose is obtaining a new access token
without re-authentication.

---

## Refresh Token Entity

Store tokens as **hashed values** — never plaintext. The `FamilyId` groups all tokens
issued from the same login, enabling full family revocation on reuse detection.

```csharp
public sealed class RefreshToken
{
    public Guid Id { get; init; }
    public string TokenHash { get; init; } = null!;   // SHA-256 hash of the raw token
    public string JwtId { get; init; } = null!;        // jti claim of the paired access token
    public string UserId { get; init; } = null!;
    public Guid FamilyId { get; init; }                // all tokens from one login share this
    public DateTimeOffset ExpiresAtUtc { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public bool Used { get; private set; }     // set when this token is rotated (reuse detection)
    public bool Revoked { get; private set; }

    /// <summary>Call when rotating: marks as used AND revoked so reuse is detectable.</summary>
    public void MarkUsed() { Used = true; Revoked = true; }

    /// <summary>Call for admin/family revocation without rotation (e.g. logout, role change).</summary>
    public void Revoke() => Revoked = true;
}
```

EF Core mapping (table name, key, indexes omitted for brevity — adapt to your context).

---

## Token Issuance (Login)

```csharp
// Use DateTimeOffset.UtcNow — never DateTime.Now
private async Task<(string accessToken, string rawRefreshToken)> IssueTokenPairAsync(
    string userId,
    IEnumerable<Claim> claims,
    Guid? familyId = null,
    CancellationToken ct = default)
{
    var jti = Guid.NewGuid().ToString();

    // --- Access token ---
    var descriptor = new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity(claims.Append(new Claim(JwtRegisteredClaimNames.Jti, jti))),
        Expires = DateTime.UtcNow.AddMinutes(15),   // ✅ UtcNow
        Issuer = _options.Issuer,
        Audience = _options.Audience,
        SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key)),
            SecurityAlgorithms.HmacSha256)
    };

    var handler = new JsonWebTokenHandler();          // ✅ NOT JwtSecurityTokenHandler
    var accessToken = handler.CreateToken(descriptor);

    // --- Refresh token ---
    var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    var tokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    var refreshToken = new RefreshToken
    {
        Id = Guid.NewGuid(),
        TokenHash = tokenHash,
        JwtId = jti,
        UserId = userId,
        FamilyId = familyId ?? Guid.NewGuid(),       // new login = new family
        ExpiresAtUtc = DateTimeOffset.UtcNow.AddDays(7),
        CreatedAtUtc = DateTimeOffset.UtcNow
    };

    await _db.RefreshTokens.AddAsync(refreshToken, ct);
    await _db.SaveChangesAsync(ct);

    return (accessToken, rawToken);   // return RAW token to client; store only the hash
}
```

---

## Rotation Flow (Token Refresh Endpoint)

```
Client                         Server
  │── POST /auth/refresh ──────►│
  │   { accessToken, refreshToken }
  │                              │  1. Validate access token signature (skip lifetime)
  │                              │  2. Extract jti from claims
  │                              │  3. Hash incoming refresh token → look up by hash
  │                              │  4. Check: exists? not expired? not revoked?
  │                              │  5. Check: stored.JwtId == jti (token pair matches)
  │                              │  6. Check: reuse? (already rotated → family revocation)
  │                              │  7. Revoke OLD refresh token
  │                              │  8. Issue NEW access + refresh token pair (same FamilyId)
  │◄── 200 { newAccess, newRefresh } ─│
```

### Implementation

```csharp
public async Task<Result<TokenPair>> RefreshAsync(
    string expiredAccessToken,
    string rawRefreshToken,
    CancellationToken ct = default)
{
    // Step 1-2: validate signature, skip lifetime, extract jti
    var principal = await GetPrincipalFromExpiredTokenAsync(expiredAccessToken, _tvp);
    if (principal is null)
        return Result.Failure<TokenPair>("Invalid access token");

    var jti = principal.FindFirstValue(JwtRegisteredClaimNames.Jti);
    var userId = principal.FindFirstValue("sub");
    if (jti is null || userId is null)
        return Result.Failure<TokenPair>("Invalid token claims");

    // Step 3-5: look up stored token by hash
    var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawRefreshToken)));
    var stored = await _db.RefreshTokens
        .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

    if (stored is null || stored.ExpiresAtUtc < DateTimeOffset.UtcNow || stored.Revoked)
        return Result.Failure<TokenPair>("Refresh token invalid or expired");

    if (stored.JwtId != jti)
        return Result.Failure<TokenPair>("Token pair mismatch");

    // Step 6: reuse detection — if this token was already rotated, revoke the family
    // (A token that was already rotated means someone is replaying an old token)
    // Implementation: store a "used" flag; if used → revoke entire family
    if (stored.Used)
    {
        await RevokeFamilyAsync(stored.FamilyId, ct);
        return Result.Failure<TokenPair>("Token reuse detected — all sessions revoked");
    }

    // Step 7: mark old token as used + revoked
    stored.MarkUsed();   // sets Used = true, Revoked = true
    await _db.SaveChangesAsync(ct);

    // Step 8: issue new pair, same FamilyId
    var (newAccess, newRaw) = await IssueTokenPairAsync(
        userId, principal.Claims, stored.FamilyId, ct);

    return Result.Success(new TokenPair(newAccess, newRaw));
}

private async Task RevokeFamilyAsync(Guid familyId, CancellationToken ct)
{
    var tokens = await _db.RefreshTokens
        .Where(t => t.FamilyId == familyId && !t.Revoked)
        .ToListAsync(ct);

    foreach (var t in tokens)
        t.Revoke();

    await _db.SaveChangesAsync(ct);
}
```

---

## Revocation Store (Multi-Instance)

For revoking access tokens before their natural expiry, check a **distributed** store on
every authenticated request. Use Redis or `HybridCache` (see `dotnet-caching`).
**Never `IMemoryCache`** — it is per-process and blind to other instances.

```csharp
// Revocation middleware — runs after UseAuthentication
// Uses IDistributedCache for a presence/absence check.
// HybridCache exposes GetOrCreateAsync / SetAsync / RemoveAsync — there is NO GetOrDefaultAsync.
public sealed class TokenRevocationMiddleware(
    RequestDelegate next,
    IDistributedCache cache)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var jti = context.User.FindFirstValue(JwtRegisteredClaimNames.Jti);
        if (jti is not null)
        {
            var entry = await cache.GetAsync($"revoked:{jti}");
            if (entry is not null)   // key present == revoked
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
        }
        await next(context);
    }
}

// When revoking (e.g. logout, role change):
await cache.SetAsync(
    $"revoked:{jti}",
    [1],   // sentinel value; only presence matters
    new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = remainingTokenLifetime });
```

Register middleware AFTER `UseAuthentication` and `UseAuthorization`.

---

## Security Checklist

- Raw refresh token stored client-side in HttpOnly cookie (XSS protection)
- Only the hash is persisted server-side
- Rotation: every refresh issues a new token, old one immediately invalidated
- Reuse → full family revocation (detects theft)
- Revocation store: distributed (Redis/HybridCache), not in-memory
- `DateTime.UtcNow` / `DateTimeOffset.UtcNow` everywhere — never `.Now`
- `JsonWebTokenHandler` for issuance and validation — not `JwtSecurityTokenHandler`
