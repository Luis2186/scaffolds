# Authorization — RBAC, ABAC, and Resource-Based

## Policy Registration

All authorization is policy-based. Register policies in `AddAuthorization`; never
scatter raw role string checks in handler code.

```csharp
builder.Services.AddAuthorization(options =>
{
    // RBAC — role-based
    options.AddPolicy("admin", policy => policy.RequireRole("admin"));
    options.AddPolicy("editor", policy => policy.RequireRole("admin", "editor"));

    // Claims-based (fine-grained permissions)
    options.AddPolicy("resources:create", policy =>
        policy.RequireClaim("resources:create", "true"));

    options.AddPolicy("resources:delete", policy =>
        policy.RequireClaim("resources:delete", "true"));

    // ABAC — custom requirement (see below)
    options.AddPolicy("ResourceOwner", policy =>
        policy.Requirements.Add(new ResourceOwnerRequirement()));
});
```

Protect endpoints with named policies — never hardcode roles inline:

```csharp
// Minimal API
app.MapPost("/api/resources", Handle).RequireAuthorization("resources:create");
app.MapDelete("/api/resources/{id}", Handle).RequireAuthorization("resources:delete");

// Controller / attribute style
[Authorize(Policy = "admin")]
public IActionResult ManageUsers() { ... }
```

---

## RBAC — Role Claims in JWT

Assign role claims when issuing the token:

```csharp
var claims = new List<Claim>
{
    new(JwtRegisteredClaimNames.Sub, user.Id),
    new(ClaimTypes.Role, "editor"),        // or a custom "role" claim
    new("resources:create", "true"),
    new("resources:update", "true"),
};
```

Group permissions into roles at role-definition time so you only need to change the
role definition — not every token or every policy — when permissions evolve.

---

## ABAC — IAuthorizationRequirement + AuthorizationHandler

Use when the decision depends on runtime attributes of the user AND the resource
(e.g. "only the owner of a resource can edit it").

### Requirement (marker)

```csharp
public sealed class ResourceOwnerRequirement : IAuthorizationRequirement { }
```

### Handler (fetches resource context, makes the call)

```csharp
public sealed class ResourceOwnerHandler
    : AuthorizationHandler<ResourceOwnerRequirement, OwnedResource>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ResourceOwnerRequirement requirement,
        OwnedResource resource)
    {
        var userId = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (userId is not null && userId == resource.OwnerId)
            context.Succeed(requirement);

        // Do NOT call context.Fail() here — let other handlers participate
        return Task.CompletedTask;
    }
}
```

### Registration

```csharp
builder.Services.AddScoped<IAuthorizationHandler, ResourceOwnerHandler>();
```

---

## Resource-Based Authorization in Endpoints

Call `IAuthorizationService.AuthorizeAsync` with the resource instance after loading it.
Do NOT load + authorize in separate steps — always fetch first, then authorize.

```csharp
private static async Task<IResult> Handle(
    Guid id,
    IResourceRepository repo,
    IAuthorizationService authz,
    ClaimsPrincipal user,
    CancellationToken ct)
{
    var resource = await repo.GetByIdAsync(id, ct);
    if (resource is null)
        return Results.NotFound();

    var result = await authz.AuthorizeAsync(user, resource, new ResourceOwnerRequirement());
    if (!result.Succeeded)
        return Results.Forbid();

    // ... mutate and save
    return Results.NoContent();
}
```

Return `403 Forbidden` (not `404`) when the resource exists but the user is not
authorized — unless leaking the resource's existence is itself a security concern.

---

## Claims Transformation

Use `IClaimsTransformation` to enrich principal claims after authentication (e.g.,
load database permissions, merge external IdP claims with local roles):

```csharp
public sealed class PermissionClaimsTransformation : IClaimsTransformation
{
    private readonly IPermissionRepository _permissions;

    public PermissionClaimsTransformation(IPermissionRepository permissions)
        => _permissions = permissions;

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        // IMPORTANT: TransformAsync is called on EVERY AuthenticateAsync, which ASP.NET Core
        // invokes multiple times per request (once for authentication + once per authorization
        // evaluation). Without a guard, this appends duplicate identities and re-hits the DB.
        const string sentinel = "perms_loaded";
        if (principal.HasClaim(c => c.Type == sentinel))
            return principal;

        var userId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (userId is null) return principal;

        var perms = await _permissions.GetForUserAsync(userId);
        var identity = new ClaimsIdentity();
        identity.AddClaim(new Claim(sentinel, "1"));
        foreach (var p in perms)
            identity.AddClaim(new Claim(p.Type, p.Value));

        principal.AddIdentity(identity);
        return principal;
    }
}

// Registration
builder.Services.AddScoped<IClaimsTransformation, PermissionClaimsTransformation>();
```

> **Idempotency requirement:** `TransformAsync` may be called multiple times per request.
> Always guard with a sentinel claim (as shown above) to avoid duplicate DB lookups and
> duplicate identities. Cache the result if permission lookup is expensive (see `dotnet-caching`).

---

## Decision Guide

| Access rule | Pattern |
|---|---|
| "Only admins" | RBAC policy — `RequireRole("admin")` |
| "Users with `resource:delete` permission" | Claims policy — `RequireClaim("resource:delete")` |
| "Only the owner of this specific record" | ABAC — `IAuthorizationRequirement` + resource instance |
| "Region managers for their own region" | ABAC with context data loaded in handler |
| "Claims from external IdP + local DB" | `IClaimsTransformation` |

---

## Anti-Patterns

```
❌ if (User.IsInRole("admin")) — ad-hoc role check; bypasses policy pipeline
❌ Hardcoded role strings in multiple handlers — centralise in AddAuthorization
❌ Returning 401 for "not owner" (should be 403 unless hiding existence)
❌ Loading the resource AFTER calling AuthorizeAsync — always load first
❌ Putting business logic in AuthorizationHandler — keep it thin (check & succeed/fail only)
❌ Forgetting to register IAuthorizationHandler in DI — handler silently never runs
```
