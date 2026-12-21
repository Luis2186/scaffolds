---
name: dotnet-auth
description: "Trigger: authentication, authorization, JWT, OIDC, refresh token, token revocation, RBAC, ABAC, authorization policy, claims. Generic .NET auth patterns: JWT validation, refresh-with-rotation, revocation store, policy-based authorization."
license: MIT
metadata:
  author: scaffolds
  version: "1.0"
---

## Activation Contract

Activate when the task involves any of:
- JWT bearer token validation (issuing or validating)
- Refresh token flow or revocation
- Role-based (RBAC) or attribute-based (ABAC) authorization policies
- OIDC / external IdP integration (Entra, Auth0, Keycloak)
- Protecting endpoints with named policies

---

## Hard Rules

```
✅ Validate JWTs with JsonWebTokenHandler — NEVER the legacy JwtSecurityTokenHandler
✅ Validate issuer, audience, signing key, AND lifetime on every incoming token
✅ Keep ClockSkew small; do NOT rely on the 5-min default for short-lived tokens
✅ Use DateTime.UtcNow / DateTimeOffset.UtcNow for all token timestamps — NEVER DateTime.Now
✅ Access tokens: short-lived (5–15 min)
✅ Refresh tokens: long-lived but ROTATED on every use (issue new, invalidate old)
✅ Refresh token reuse detected → revoke the entire token family immediately
✅ Store refresh tokens HASHED at rest — never plaintext
✅ Revocation store MUST be distributed (IDistributedCache backed by Redis) for multi-instance deployments
✅ Authorization is policy-based: AddAuthorization + named policies + RequireAuthorization("policy")
✅ RBAC via role claims in policies; ABAC via IAuthorizationRequirement + AuthorizationHandler<T>
✅ Signing keys / secrets come from config or a vault — NEVER hardcoded
✅ HTTPS only; strict aud/iss validation; authentication (who) is separate from authorization (what)
❌ NEVER IMemoryCache for revocation in multi-instance deployments — tokens survive restarts wrong
❌ NEVER scatter ad-hoc role string checks inside handlers — centralise in policies
❌ NEVER use JwtSecurityTokenHandler for validation (legacy, slower, weaker)
❌ NEVER DateTime.Now for token timestamps (timezone bug in UTC-offset environments)
```

---

## Decision Gates

| Scenario | Approach |
|---|---|
| Validate incoming bearer tokens | `AddAuthentication().AddJwtBearer(...)` + `TokenValidationParameters` + `JsonWebTokenHandler` |
| External IdP (Entra / Auth0 / Keycloak) | Validate via OIDC authority/metadata — you only validate, never issue |
| Issue your own JWTs + refresh | JWT generation + refresh-with-rotation (see `references/refresh-tokens.md`) |
| Revoke before natural expiry | `IDistributedCache` (Redis-backed) revocation store checked per request — cross-ref `dotnet-caching` |
| Short access TTL acceptable | Skip revocation store; rely on TTL (simpler, less infra) |
| Role-based access control | Named policy mapping role claims (RBAC) |
| Per-resource / context-based access | `IAuthorizationRequirement` + `AuthorizationHandler<T>` + `IAuthorizationService.AuthorizeAsync` (ABAC) |

---

## Execution Steps

1. Read `references/jwt-validation.md` before writing any token validation code.
2. If issuing tokens: read `references/refresh-tokens.md` for the full rotation + revocation flow.
3. If writing authorization rules: read `references/authorization.md` for RBAC / ABAC patterns.
4. Apply Hard Rules check: confirm `JsonWebTokenHandler`, `DateTime.UtcNow`, distributed store, hashed refresh tokens.
5. Register policies in `AddAuthorization`; protect endpoints with `RequireAuthorization("PolicyName")` (cross-ref `vsa-api`).
6. Wire revocation middleware AFTER `UseAuthentication` / `UseAuthorization` if revocation store is used (cross-ref `dotnet-caching`).

---

## Output Contract

- `AddAuthentication` + `AddJwtBearer` configured with all four `TokenValidationParameters` flags true
- `JsonWebTokenHandler` used (not `JwtSecurityTokenHandler`)
- All token timestamps use `DateTime.UtcNow` / `DateTimeOffset.UtcNow`
- Refresh tokens: rotated on use, hashed at rest, family-revoked on reuse
- Revocation store: `IDistributedCache` backed by Redis — NOT `IMemoryCache` (single-node only) and NOT `HybridCache` (sentinel presence-check pattern requires `GetAsync`, not `GetOrCreateAsync`)
- Authorization: named policies only; no ad-hoc role strings in handler code

---

## References

- [`references/jwt-validation.md`](references/jwt-validation.md) — `AddJwtBearer`, `TokenValidationParameters`, `JsonWebTokenHandler`, OIDC authority setup, common pitfalls
- [`references/refresh-tokens.md`](references/refresh-tokens.md) — refresh + rotation flow, reuse detection, family revocation, hashed storage, distributed revocation store
- [`references/authorization.md`](references/authorization.md) — RBAC role policies, ABAC `IAuthorizationRequirement`, resource-based authorization, claims transformation
- Cross-ref: `dotnet-caching` — distributed revocation store via `IDistributedCache` / Redis
- Cross-ref: `vsa-api` — endpoint protection patterns with `RequireAuthorization`
