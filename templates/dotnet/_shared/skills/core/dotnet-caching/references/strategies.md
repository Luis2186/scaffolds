# Caching Strategies Reference

## The Five Strategies

Always name the strategy you're using — it communicates intent and makes the tradeoffs explicit.

### 1. Cache-Aside (Lazy Loading)

**How it works**: app checks cache → on miss, loads from DB → stores in cache → next read hits cache.

**When**: data read often but can tolerate occasional misses; flexible, most widely used pattern.

This shows the pattern by hand. In code, `IFusionCache.GetOrSetAsync` does the same in one call and adds stampede protection; see `fusioncache-performance.md`.

```csharp
public async Task<ProductResponse?> GetByIdAsync(int id)
{
    string cacheKey = $"product:{id}";

    ProductResponse? product = cache.Get<ProductResponse>(cacheKey);
    if (product is not null) return product;

    product = await repository.GetResponseByIdAsync(id);
    if (product is not null)
    {
        cache.Set(cacheKey, product, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
        });
    }

    return product;
}
```

**Pros**: simple, loads on demand, reduces DB load on repeated reads.
**Cons**: first read after write is a cache miss; stale data until invalidated.

---

### 2. Read-Through

**How it works**: app asks cache → cache loads from DB automatically on miss → returns result.

**When**: frequently accessed data; you want the cache layer to own all loading logic. `HybridCache.GetOrCreateAsync` implements this natively.

```csharp
public async Task<Product?> GetByIdAsync(int id)
{
    return await cache.GetOrCreateAsync<Product?>(
        $"product:{id}",
        async token => await repository.GetByIdAsync(id),
        new HybridCacheEntryOptions { Expiration = TimeSpan.FromMinutes(10) }
    );
}
```

**Pros**: centralizes load-on-miss logic; application code is clean; HybridCache prevents cache stampede.
**Cons**: application has less direct control over DB reads; cache must support read-through capability.

---

### 3. Write-Through

**How it works**: write hits both cache and DB in the same operation → immediate consistency.

**When**: consistency-critical data (balances, inventory) where reads must always see the latest write.

```csharp
public async Task AddAsync(Product product)
{
    await repository.AddAsync(product);

    await cache.SetAsync($"product:{product.Id}", product,
        new HybridCacheEntryOptions { Expiration = TimeSpan.FromMinutes(10) });
}
```

**Pros**: cache and DB always in sync; reads can always trust the cache.
**Cons**: every write pays the cost of two operations; does not reduce DB write load.

---

### 4. Write-Around

**How it works**: writes go directly to DB, bypassing cache → cache only updates on next read miss.

**When**: write-heavy systems where cache updates on every write would be expensive; data is read infrequently or can tolerate staleness until the next read.

Differs from Cache-Aside only on the write side: Cache-Aside can invalidate or update the cache on writes; Write-Around ignores the cache entirely on writes.

```csharp
public async Task AddAsync(Product product)
{
    // Write only to DB — cache not touched
    await repository.AddAsync(product);
}

// Reads use Cache-Aside or Read-Through as normal
```

**Pros**: reduces overhead on frequent writes; no cache invalidation on writes.
**Cons**: potentially serves stale data from cache until the next read; cache can lag behind DB.

**Note**: Write-Around is typically combined with Cache-Aside or Read-Through for reads.

---

### 5. Write-Behind (Write-Back)

**How it works**: write goes to cache first → background worker flushes to DB asynchronously.

**When**: high-write-throughput scenarios where immediate DB consistency is not required (e.g. shopping carts, gaming session state, analytics counters). Eventual consistency is acceptable.

Implementation uses a bounded `Channel<T>` as the in-process queue and a `BackgroundService` as the flusher:

```csharp
// Registration
BoundedChannelOptions channelOptions = new(100)
{
    FullMode = BoundedChannelFullMode.Wait
};
services.AddSingleton(_ => Channel.CreateBounded<CartDispatchEvent>(channelOptions));
services.AddHostedService<WriteBackFlusherService>();

// Write path — cache first, DB later
public async Task<CartResponse> AddAsync(CartRequest request)
{
    Cart cart = new() { Id = Guid.CreateVersion7(), Items = request.Items };
    string cacheKey = $"cart:{cart.Id}";

    CartResponse response = cart.MapToResponse();
    await cache.SetAsync(cacheKey, response);                          // immediate
    await channel.Writer.WriteAsync(new CartDispatchEvent(cart));      // queued

    return response;
}

// Background flusher
public class WriteBackFlusherService(
    IServiceScopeFactory scopeFactory,
    Channel<CartDispatchEvent> channel) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (CartDispatchEvent evt in channel.Reader.ReadAllAsync(stoppingToken))
        {
            using IServiceScope scope = scopeFactory.CreateScope();
            ICartRepository repo = scope.ServiceProvider.GetRequiredService<ICartRepository>();

            Cart? existing = await repo.GetByIdAsync(evt.Cart.Id);
            if (existing is null) await repo.AddAsync(evt.Cart);
            else await repo.UpdateAsync(evt.Cart);
        }
    }
}
```

**Pros**: very fast writes; dramatically reduces DB write load; high throughput.
**Cons**: risk of data loss if process crashes before flush; requires conflict resolution logic; cache and DB are temporarily inconsistent.

---

## HybridCache GA Status

`Microsoft.Extensions.Caching.Hybrid` (HybridCache) is generally available, so no `#pragma` suppression is needed. Prefer `IFusionCache` for its options (fail-safe, timeouts, eager refresh, backplane); when code needs the `HybridCache` type, register FusionCache with `.AsHybridCache()`.

---

## Choosing a Strategy

| Scenario | Strategy |
|---|---|
| Read-heavy, occasional writes | Cache-Aside or Read-Through |
| Must be consistent after write | Write-Through |
| Write-heavy, reads can be slightly stale | Write-Around |
| Very high write throughput, eventual consistency ok | Write-Behind |
| Full HTTP response (public GET) | Output Cache (see output-cache.md) |

Key factors to weigh: read/write ratio, consistency requirements, acceptable staleness, and DB write load tolerance.
