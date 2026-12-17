---
name: dotnet-caching
description: "Caching patterns with HybridCache, FusionCache, Redis, Output Cache, and write strategies (write-behind, write-through) in .NET. Trigger: caching, Redis, cache invalidation, output cache, cache decorators, caching strategy."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.1"
---

## When to Use

- Adding caching to read queries or repository calls
- Setting up Redis as distributed cache
- Implementing cache invalidation strategies
- Using HybridCache (L1 + L2)
- Implementing cache-aside pattern with Scrutor decorators
- Caching full HTTP responses (Output Cache)
- Choosing a write strategy (write-through, write-behind, write-around)

---

## Critical Rules

```
✅ Use FusionCache directly via IFusionCache — it provides backplane support and richer options than raw HybridCache
✅ Cache READS only — never cache write operations (except Write-Behind/Write-Through by design)
✅ Decorator pattern via Scrutor for transparent caching
✅ Cache invalidation on write (command handlers or domain event handlers)
✅ Use Redis as L2 (distributed) + in-memory as L1 (local)
✅ Redis Pub/Sub backplane for cache invalidation across nodes
✅ Cache keys must be deterministic and meaningful
✅ Name the caching strategy you're using — makes tradeoffs explicit and reviewable
✅ Prefer tag-based invalidation over manual key tracking — one call evicts related entries
❌ NEVER: Cache without expiration — always set TTL
❌ NEVER: Cache mutable objects — cache response DTOs only
❌ NEVER: Rely only on TTL for invalidation — invalidate on writes

# OUTPUT CACHE — SECURITY HARD RULE
❌ NEVER: Apply output cache to an authenticated endpoint without varying by user identity
   (SetVaryByValue with ClaimsPrincipal user id). Omitting this serves one user's cached
   response to a different user — data leakage. Either vary by user or disable output cache
   on that endpoint entirely.
```

---

## FusionCache Setup (Recommended)

```csharp
// Registration
builder.Services.AddFusionCache()
    .WithDefaultEntryOptions(new FusionCacheEntryOptions
    {
        Duration = TimeSpan.FromMinutes(5),           // L1 (memory) TTL
        DistributedCacheDuration = TimeSpan.FromMinutes(30),  // L2 (Redis) TTL
        IsFailSafeEnabled = true,                     // Serve stale on failure
        FailSafeMaxDuration = TimeSpan.FromHours(1),
        FailSafeThrottleDuration = TimeSpan.FromSeconds(30)
    })
    .WithSerializer(new FusionCacheSystemTextJsonSerializer())
    .WithDistributedCache(
        new RedisCache(new RedisCacheOptions
        {
            Configuration = builder.Configuration.GetConnectionString("Redis")
        }))
    .WithBackplane(
        new RedisBackplane(new RedisBackplaneOptions
        {
            Configuration = builder.Configuration.GetConnectionString("Redis")
        }))
    // IFusionCache is registered automatically — inject it directly in decorators and handlers
```

---

## Cache Decorator Pattern (via Scrutor)

```csharp
// 1. Define the query handler (no caching knowledge)
internal sealed class GetCompanyQueryHandler
    : IQueryHandler<GetCompanyQuery, CompanyResponse>
{
    private readonly IDbConnectionFactory _dbConnectionFactory;

    public GetCompanyQueryHandler(IDbConnectionFactory dbConnectionFactory)
    {
        _dbConnectionFactory = dbConnectionFactory;
    }

    public async Task<Result<CompanyResponse>> Handle(
        GetCompanyQuery query, CancellationToken cancellationToken)
    {
        // Pure data access — no caching concern
        using var connection = _dbConnectionFactory.CreateConnection();
        const string sql = "SELECT ... FROM companies.companies WHERE id = @CompanyId";
        var company = await connection.QuerySingleOrDefaultAsync<CompanyResponse>(
            sql, new { query.CompanyId });

        return company is not null
            ? company
            : Result.Failure<CompanyResponse>(CompanyErrors.NotFound);
    }
}

// 2. Create caching decorator
internal sealed class CachedGetCompanyQueryHandler
    : IQueryHandler<GetCompanyQuery, CompanyResponse>
{
    private readonly IQueryHandler<GetCompanyQuery, CompanyResponse> _inner;
    private readonly IFusionCache _cache;

    public CachedGetCompanyQueryHandler(
        IQueryHandler<GetCompanyQuery, CompanyResponse> inner,
        IFusionCache cache)
    {
        _inner = inner;
        _cache = cache;
    }

    public async Task<Result<CompanyResponse>> Handle(
        GetCompanyQuery query, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.Company(query.CompanyId);

        // Tag the entry with CacheTags.Company so RemoveByTagAsync can evict it.
        // Tags are explicit labels — they are NOT key prefixes.
        var cached = await _cache.GetOrSetAsync(
            cacheKey,
            async (ctx, ct) =>
            {
                var result = await _inner.Handle(query, ct);
                return result.IsSuccess ? result.Value : null;
            },
            tags: [CacheTags.Company],
            token: cancellationToken);

        return cached is not null
            ? cached
            : Result.Failure<CompanyResponse>(CompanyErrors.NotFound);
    }
}

// 3. Register decorator via Scrutor
services.Decorate<
    IQueryHandler<GetCompanyQuery, CompanyResponse>,
    CachedGetCompanyQueryHandler>();
```

---

## Cache Key Management

```csharp
public static class CacheKeys
{
    // Single entity
    public static string Company(Guid id) => $"companies:{id}";
    public static string Person(Guid id) => $"personnel:{id}";

    // Collections/queries
    public static string CompanyList(string? search, int page, int pageSize) =>
        $"companies:list:{search ?? "all"}:{page}:{pageSize}";
}

// Tags used for bulk eviction — tags are LABELS attached at write time,
// not key prefixes. Pass the same tag to RemoveByTagAsync to evict all
// entries that were set with that tag.
public static class CacheTags
{
    public const string Company = "company";
    public const string Personnel = "personnel";
}
```

---

## Cache Invalidation on Write

### In Command Handler

```csharp
internal sealed class UpdateCompanyCommandHandler
    : ICommandHandler<UpdateCompanyCommand>
{
    private readonly ICompanyRepository _companyRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFusionCache _cache;

    public async Task<Result> Handle(
        UpdateCompanyCommand command, CancellationToken cancellationToken)
    {
        var company = await _companyRepository.GetByIdAsync(
            new CompanyId(command.CompanyId), cancellationToken);

        if (company is null)
            return Result.Failure(CompanyErrors.NotFound);

        var result = company.UpdateName(command.Name);
        if (result.IsFailure)
            return result;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Invalidate cache after successful write
        await _cache.RemoveAsync(
            CacheKeys.Company(command.CompanyId),
            token: cancellationToken);

        return Result.Success();
    }
}
```

### Via Domain Event Handler (Preferred)

```csharp
internal sealed class CompanyUpdatedCacheInvalidator
    : IDomainEventHandler<CompanyUpdatedDomainEvent>
{
    private readonly IFusionCache _cache;

    public CompanyUpdatedCacheInvalidator(IFusionCache cache)
    {
        _cache = cache;
    }

    public async Task Handle(
        CompanyUpdatedDomainEvent domainEvent,
        CancellationToken cancellationToken)
    {
        // Evict all entries tagged CacheTags.Company in one call.
        // This covers the single-entity key AND any list/query keys that were
        // also tagged at write time. Tags must match what was passed to GetOrSetAsync.
        await _cache.RemoveByTagAsync(CacheTags.Company, token: cancellationToken);
    }
}
```

---

## Output Caching (API Response Level)

```csharp
// For GET endpoints that don't change frequently
builder.Services.AddOutputCache(options =>
{
    options.AddPolicy("Companies", builder =>
        builder.Expire(TimeSpan.FromMinutes(5))
               .Tag("companies"));
});

app.UseOutputCache();

// On endpoint
app.MapGet("api/v1/companies", ...)
    .CacheOutput("Companies");

// Invalidate output cache
app.MapPost("api/v1/companies", async (
    ...,
    IOutputCacheStore cacheStore,
    CancellationToken cancellationToken) =>
{
    // ... create company
    await cacheStore.EvictByTagAsync("companies", cancellationToken);
});
```

---

## Decision Tree

```
Frequently read, rarely written?          → FusionCache with decorator (Cache-Aside or Read-Through)
Cache full HTTP responses?                → Output Cache middleware + tag eviction
Authed endpoint + output cache needed?   → SetVaryByValue by user id, or don't output cache
API under multiple instances?             → Redis-backed Output Cache
Expensive computation?                   → FusionCache in handler
Need cross-node invalidation?            → Redis backplane (FusionCache)
Cache entire query result?               → Cache at query handler level
Cache individual entity?                 → Cache at repository decorator
Need stale-while-revalidate?            → FusionCache fail-safe mode
Consistency-critical writes?             → Write-Through strategy
High write throughput, eventual ok?      → Write-Behind (Channel<T> + BackgroundService)
Write-heavy, reads tolerate stale?       → Write-Around
Invalidate a group of related entries?   → Tag-based eviction (prefer over key prefix scans)
```

---

## Anti-Patterns

```
❌ Caching without expiration (memory leak)
❌ Caching mutable domain entities (cache response DTOs instead)
❌ Only TTL-based invalidation (stale data after writes)
❌ Cache stampede (multiple concurrent cache misses) — FusionCache prevents this
❌ Caching in write operations (commands) — unless intentionally Write-Through or Write-Behind
❌ Using IMemoryCache directly — use FusionCache/HybridCache abstraction
❌ Hardcoded cache keys — use CacheKeys static class
❌ Inconsistent key naming — use deterministic patterns
❌ Output Cache on authenticated endpoints without VaryByValue(user id) — data leakage
❌ Manual key prefix scans for invalidation — use tag-based eviction
❌ Unnamed caching strategy — always say which of the 5 you're implementing
```

---

## References

- `references/output-cache.md` — Output Cache setup, named policies, VaryBy options, tag eviction, Redis-backed store, auth security rule
- `references/strategies.md` — All 5 caching strategies (Cache-Aside, Read-Through, Write-Through, Write-Around, Write-Behind) with implementations and tradeoffs; HybridCache GA status
