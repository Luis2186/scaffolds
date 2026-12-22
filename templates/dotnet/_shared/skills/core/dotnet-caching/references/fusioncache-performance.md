# FusionCache for performance

Options and defaults from the FusionCache v2 docs (`docs/Options.md`, `docs/StepByStep.md`). Packages:

| Package | For |
|---|---|
| `ZiggyCreatures.FusionCache` | The cache (L1) |
| `ZiggyCreatures.FusionCache.Serialization.SystemTextJson` | The serializer, needed by L2 and by auto-clone |
| `Microsoft.Extensions.Caching.StackExchangeRedis` | L2 on Redis |
| `ZiggyCreatures.FusionCache.Backplane.StackExchangeRedis` | Backplane: tells the other nodes to drop their L1 copy |
| `ZiggyCreatures.FusionCache.OpenTelemetry` | Traces and metrics |

## Entry options that change speed

| Option | Default | What it does | Use it when |
|---|---|---|---|
| `Duration` | 30 s | Logical life of the entry | Always set it per kind of data |
| `IsFailSafeEnabled` | false | Keeps an expired value to fall back on | The source can be slow or fail |
| `FailSafeMaxDuration` | 1 day | How long that fallback is kept | With fail-safe |
| `FailSafeThrottleDuration` | 30 s | How long a fallback is reused before trying the source again | With fail-safe |
| `FactorySoftTimeout` | none | With a fallback, stop waiting for the factory after this and return the fallback; the factory finishes in background | p99 matters more than freshness |
| `FactoryHardTimeout` | none | Stop waiting even without a fallback (throws `SyntheticTimeoutException`) | A request must never hang on the source |
| `AllowTimedOutFactoryBackgroundCompletion` | true | A timed-out factory still updates the cache | Keep true |
| `EagerRefreshThreshold` | none | After this fraction of `Duration` (0.0–1.0), the next read refreshes in background | Hot keys: no request ever waits for an expired one |
| `JitterMaxDuration` | none | Adds a random 0..N to each expiration | Several nodes, many keys set together |
| `DistributedCacheSoftTimeout` / `HardTimeout` | none | Same as the factory timeouts, for each L2 call | Redis latency must not reach the API |
| `AllowBackgroundDistributedCacheOperations` | false | Does not wait for L2 writes | Writes to Redis are slower than the response budget |
| `MemoryCacheDuration` / `DistributedCacheDuration` | `Duration` | A different life per level | L1 short, L2 long, when there is no backplane |
| `SkipDistributedCacheRead` / `Write` | false | Skip L2 for an entry | Per-node data, or data too big for Redis |
| `EnableAutoClone` | false | Returns a copy, through the serializer, on each read | Callers mutate the value. It costs a serialization per read |

Cache-wide options (`.WithOptions`): `DistributedCacheCircuitBreakerDuration` stops calling a failing Redis for that long.

## Registration

```csharp
// Program.cs, or the module's registration. Values are a starting point; tune them with the metrics.
string? redis = builder.Configuration.GetConnectionString("Redis");

builder.Services.AddFusionCache()
    .WithOptions(options =>
    {
        options.DistributedCacheCircuitBreakerDuration = TimeSpan.FromSeconds(2);
    })
    .WithDefaultEntryOptions(new FusionCacheEntryOptions
    {
        Duration = TimeSpan.FromMinutes(5),
        IsFailSafeEnabled = true,
        FailSafeMaxDuration = TimeSpan.FromHours(2),
        FailSafeThrottleDuration = TimeSpan.FromSeconds(30),
        FactorySoftTimeout = TimeSpan.FromMilliseconds(100),
        FactoryHardTimeout = TimeSpan.FromMilliseconds(1500),
        EagerRefreshThreshold = 0.9f,
        JitterMaxDuration = TimeSpan.FromSeconds(2),
        DistributedCacheSoftTimeout = TimeSpan.FromSeconds(1),
        DistributedCacheHardTimeout = TimeSpan.FromSeconds(2),
        AllowBackgroundDistributedCacheOperations = true,
    })
    .WithSerializer(new FusionCacheSystemTextJsonSerializer())
    .WithDistributedCache(new RedisCache(new RedisCacheOptions { Configuration = redis }))
    .WithBackplane(new RedisBackplane(new RedisBackplaneOptions { Configuration = redis }));

// Only if some code takes Microsoft's HybridCache.
// builder.Services.AddFusionCache().AsHybridCache();
```

With one instance and no Redis, stop after `WithDefaultEntryOptions`: L1 alone, no serializer needed (unless `EnableAutoClone`).

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddFusionCacheInstrumentation())
    .WithMetrics(metrics => metrics.AddFusionCacheInstrumentation());
```

## A cached query handler (no Mediator)

```csharp
public static class OrderCacheKeys
{
    public const string Tag = "orders";

    public static string Order(Guid id) => $"orders:{id}";
}

public sealed class GetOrderHandler(AppDbContext db, IFusionCache cache)
{
    public async Task<Result<OrderResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        string key = OrderCacheKeys.Order(id);
        OrderResponse? order = await cache.GetOrSetAsync<OrderResponse?>(
            key,
            (_, token) => LoadAsync(id, token),
            tags: [OrderCacheKeys.Tag],
            token: ct);

        return order is null ? OrderErrors.NotFound(id) : order;
    }

    private Task<OrderResponse?> LoadAsync(Guid id, CancellationToken ct) =>
        db.Orders
            .Where(o => o.Id == id)
            .Select(o => new OrderResponse(o.Id, o.CustomerName, o.Status, o.CreatedAt))
            .FirstOrDefaultAsync(ct);
}
```

A missing order is cached as `null` too, for the same `Duration`: that protects the database from repeated reads of ids that do not exist. If a new order must be visible at once, remove its key when it is created.

## A caching decorator (projects with a handler pipeline or Scrutor)

When every query goes through one interface, keep the handler free of caching and wrap it:

```csharp
internal sealed class CachedGetCompanyQueryHandler(
    IQueryHandler<GetCompanyQuery, CompanyResponse> inner,
    IFusionCache cache) : IQueryHandler<GetCompanyQuery, CompanyResponse>
{
    public async Task<Result<CompanyResponse>> Handle(GetCompanyQuery query, CancellationToken ct)
    {
        string key = CompanyCacheKeys.Company(query.CompanyId);
        CompanyResponse? company = await cache.GetOrSetAsync<CompanyResponse?>(
            key,
            (_, token) => LoadAsync(query, token),
            tags: [CompanyCacheKeys.Tag],
            token: ct);

        return company is null ? CompanyErrors.NotFound : company;
    }

    private async Task<CompanyResponse?> LoadAsync(GetCompanyQuery query, CancellationToken ct)
    {
        Result<CompanyResponse> result = await inner.Handle(query, ct);
        return result.IsSuccess ? result.Value : null;
    }
}

// Registration (Scrutor)
services.Decorate<IQueryHandler<GetCompanyQuery, CompanyResponse>, CachedGetCompanyQueryHandler>();
```

Only successful results are cached; an error result is cached as `null` and returned as not found, so cache only queries whose one failure is "not found".

## Invalidation on write

```csharp
// After SaveChangesAsync succeeds, in the command handler or the domain event handler.
string key = OrderCacheKeys.Order(order.Id);
await cache.RemoveAsync(key, token: ct);

// Lists and anything else tagged "orders".
await cache.RemoveByTagAsync(OrderCacheKeys.Tag, token: ct);
```

`RemoveAsync` and `RemoveByTagAsync` reach L2 and, through the backplane, the L1 of every node. `Clear(allowFailSafe: true)` expires everything but keeps fallbacks; `Clear(false)` removes everything.

## Tests

- Hit: the factory runs once for two reads of the same key (count calls with a counter in the test).
- Invalidation: after the write, the next read runs the factory again.
- Fail-safe: with the entry expired and the factory throwing, the read returns the old value.
- With an L2, test against Redis in Testcontainers, never an in-memory fake of it.
