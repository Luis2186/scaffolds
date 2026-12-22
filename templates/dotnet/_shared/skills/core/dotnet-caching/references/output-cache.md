# Output Cache Reference

## What It Is

Output Cache (introduced in .NET 7) intercepts HTTP responses at the middleware level — storing the full serialized response (status code, headers, body) and replaying it on matching requests. Your handler, EF Core query, and business logic are never called on cache hits. This differs from `IMemoryCache`/`IDistributedCache`, which cache objects inside application code.

Built-in cache lock: when multiple requests hit an uncached resource simultaneously, only one executes the handler — others wait for the cached copy. This prevents the thundering herd problem at the HTTP layer.

## Setup

```bash
dotnet add package Microsoft.AspNetCore.OutputCaching
# For Redis-backed output cache:
dotnet add package Microsoft.AspNetCore.OutputCaching.StackExchangeRedis
```

```csharp
builder.Services.AddOutputCache();
app.UseOutputCache(); // must be after UseRouting, before MapControllers
```

## Basic Usage

```csharp
// Controller
[HttpGet]
[OutputCache]           // default: 60-second TTL
public async Task<IActionResult> GetItems(CancellationToken ct) { ... }

// Minimal API
app.MapGet("/api/items", async (DbContext db, CancellationToken ct) =>
    Results.Ok(await db.Items.ToListAsync(ct))
).CacheOutput();
```

Inline duration override:

```csharp
[OutputCache(Duration = 120)]
```

## Named Policies (Recommended)

Centralize all cache config in one place:

```csharp
builder.Services.AddOutputCache(options =>
{
    options.AddBasePolicy(policy => policy.Tag("all")); // universal eviction tag

    options.AddPolicy("ItemsPolicy", policy =>
        policy
            .Expire(TimeSpan.FromMinutes(5))
            .SetVaryByQuery("page", "pageSize", "status")
            .Tag("items")
    );

    options.AddPolicy("ItemDetailPolicy", policy =>
        policy
            .Expire(TimeSpan.FromMinutes(2))
            .SetVaryByRouteValue("id")
            .Tag("items")
            .Tag("item-detail")
    );
});
```

Reference by name:

```csharp
[OutputCache(PolicyName = "ItemsPolicy")]
// or
app.MapGet("/api/items", ...).CacheOutput("ItemsPolicy");
```

## VaryBy Options

| Method | When to Use |
|---|---|
| `SetVaryByQuery("page", "size")` | Paginated/filtered endpoints |
| `SetVaryByHeader("Accept-Language")` | Localized content |
| `SetVaryByRouteValue("id")` | Per-resource endpoints |
| `SetVaryByValue(ctx => ...)` | Custom computed key (e.g. user identity) |

## Tag-Based Eviction

Preferred over manual key tracking — evicts all entries sharing a tag in one call:

```csharp
// Inject IOutputCacheStore, then on write:
await cacheStore.EvictByTagAsync("items", cancellationToken);

// Evict one specific item (use dynamic tag in policy):
// policy.WithVaryByTagFromRouteValue(ctx => [$"item-{ctx.Request.RouteValues["id"]}"])
await cacheStore.EvictByTagAsync($"item-{id}", cancellationToken);

// Evict everything (requires AddBasePolicy with "all" tag):
await cacheStore.EvictByTagAsync("all", cancellationToken);
```

## SECURITY: Output Cache on Authenticated Endpoints

**Hard Rule**: never cache an authenticated endpoint's response without varying by the authenticated user's identity. Failure to do so causes one user's response to be served to a different user — a data leakage bug.

By default, Output Cache skips caching when an `Authorization` header is present. If you explicitly enable it on authenticated endpoints, you MUST vary by user:

```csharp
options.AddPolicy("UserItemsPolicy", policy =>
    policy
        .Expire(TimeSpan.FromMinutes(2))
        .Tag("items")
        .SetVaryByValue(ctx =>
        {
            string userId = ctx.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                         ?? "anonymous";
            return new KeyValuePair<string, string>("userId", userId);
        })
);
```

If you cannot vary by user (e.g. the response is inherently user-specific), disable output caching on that endpoint entirely.

## Redis-Backed Output Cache (Multi-Instance)

Without Redis, each instance has its own in-memory output cache — inconsistent behavior under a load balancer. Use Redis for shared, persistent storage:

```csharp
builder.Services.AddStackExchangeRedisOutputCache(options =>
{
    options.Configuration = builder.Configuration.GetConnectionString("Redis")!;
    options.InstanceName = "MyApi:";
});

builder.Services.AddOutputCache(options => { ... });
```

All `[OutputCache]` attributes, `.CacheOutput()` calls, named policies, and tag-based eviction work identically — only the storage backend changes.

Redis output cache is most valuable when:
- Your endpoint is slow (100ms+ database queries)
- You run multiple API instances behind a load balancer
- You want consistent cache behavior across instances

## Output Cache vs Application-Level Cache

| | Output Cache | FusionCache / HybridCache |
|---|---|---|
| Caches | Full HTTP response | Application objects / DTOs |
| Granularity | Per HTTP request | Per data entity or query |
| Where it runs | Middleware | Inside handler/service/decorator |
| Auth awareness | Skip or VaryByValue | Not applicable |
| Best for | Public GET endpoints | Repository, query handlers |
