---
name: dotnet-caching
description: "Trigger: caching, FusionCache, HybridCache, Redis, cache invalidation, output cache, slow query, cache performance. .NET caching with FusionCache, tuned for speed and safety."
license: MIT
metadata:
  author: gentleman-programming
  version: "2.0"
---

## Activation Contract

- Adding a cache to a read (query handler, read service, repository) or to an HTTP response.
- Tuning a cache for performance: latency, hit ratio, stampedes, slow or failing sources, several nodes.
- Invalidating cached data after a write, or choosing a write strategy (write-through, write-behind).

Measure first: add a cache only to a read that a trace or metric shows is slow or hot.

## Hard Rules

- Use FusionCache through `IFusionCache` (`ZiggyCreatures.FusionCache`). Never `IMemoryCache` or `IDistributedCache` directly. Code that must take `HybridCache` gets FusionCache via `.AsHybridCache()`.
- Read through `GetOrSetAsync`: it holds one factory per key (stampede protection). Never write get, then load, then set by hand.
- Every entry has a `Duration`. Invalidation never relies on TTL alone: a write removes or tags out what it changed.
- Cache response DTOs (records), never tracked EF entities or mutable domain objects. If a caller mutates what it gets, set `EnableAutoClone`.
- Keys and tags come from one static class per feature or module (`OrderCacheKeys`). Tag related entries and evict them with `RemoveByTagAsync`, never by scanning key prefixes.
- Turn on fail-safe with factory timeouts on every cache whose source can be slow or down.
- With Redis (L2) on several nodes, add the Redis backplane; without it, each node's L1 serves stale data after a write.
- Output Cache on an endpoint with a user needs `SetVaryByValue` by user id, or no output cache at all.
- Name the strategy in the code review: cache-aside, read-through, write-through, write-around or write-behind.
- Follow the project's conventions in cache code too: explicit types, no call as an argument of another call, `TimeProvider` for time, `CancellationToken` passed through.

## Decision Gates

| Need | Action |
|---|---|
| One process, data that may be minutes stale | L1 only: `AddFusionCache()` with no distributed cache |
| Several instances, or warm cache after a deploy | L2 Redis + serializer + Redis backplane |
| Source is slow, p99 matters | `FactorySoftTimeout` with fail-safe: serve the last value, refresh in background |
| Hot key that must never expire on a request | `EagerRefreshThreshold` (0.8–0.9) |
| Many nodes expire the same key at once | `JitterMaxDuration` |
| Redis slow or down must not slow the API | `DistributedCacheSoftTimeout`/`HardTimeout`, `AllowBackgroundDistributedCacheOperations`, circuit breaker |
| No Mediator or decorator library | Cache inside the query handler or read service |
| Pipeline or Scrutor already used | A caching decorator around the query handler |
| Whole public GET response | Output Cache with tags; see `references/output-cache.md` |
| Write path | See `references/strategies.md` |

## Execution Steps

1. Confirm the read is worth caching (trace, metric, or a documented hot path) and how stale it may be.
2. Register FusionCache once with default entry options from `references/fusioncache-performance.md`; add L2 and backplane only per the gates.
3. Add the keys and tags class; read with `GetOrSetAsync(key, factory, tags: [...], token: ct)`, and pass `options:` only where an entry differs from the defaults.
4. On each write that changes the data, `RemoveAsync(key)` or `RemoveByTagAsync(tag)` after the save succeeds (or in the domain event handler).
5. Add `AddFusionCacheInstrumentation()` to tracing and metrics (`ZiggyCreatures.FusionCache.OpenTelemetry`).
6. Test: a second read hits the cache, a write invalidates it, a failing source returns the fail-safe value.

## Output Contract

- Registration with explicit entry options, and L2/backplane only when a gate asked for them.
- A keys/tags class, the cached read, and invalidation on every write that changes the data.
- Tests for hit, invalidation and fail-safe, and the strategy named in the PR.

## References

- `references/fusioncache-performance.md`: registration, every performance option with its default and when to use it, a handler example.
- `references/strategies.md`: the five strategies, with code and tradeoffs.
- `references/output-cache.md`: Output Cache policies, tags, Redis store, the user-vary rule.
