# Optimizations, each after a measurement

## Data access (usually the biggest win)

- `AsNoTracking()` and `Select` to a DTO on reads; load only needed columns.
- One query, not one per row (N+1): include or project; count queries in a test with a command interceptor.
- Page every list; index the filter and sort columns (`dotnet-postgres`, `EXPLAIN`).
- Compiled queries (`EF.CompileAsyncQuery`) or compiled models: only when a profile shows query translation or model building in the hot path; details in `dotnet-ef`.
- Cache repeated reads with `dotnet-caching`, not with a hand-made dictionary.

## Async and I/O

- Async all the way; never block on a task. Pass the `CancellationToken` so abandoned requests stop working.
- Independent calls run together with `Task.WhenAll`; bound the parallelism (`Parallel.ForEachAsync` with `MaxDegreeOfParallelism`) so the dependency is not flooded.
- Outgoing calls through typed clients (`dotnet-http-clients`), never a client per request.

## Allocations (only on a measured hot path)

- Prefer `Span<T>`/`ReadOnlySpan<char>` and `stackalloc` for small, short-lived buffers (small and bounded size only).
- `ArrayPool<T>.Shared.Rent`/`Return` (in `try/finally`) for large temporary buffers.
- `StringBuilder` or `string.Create` in loops; avoid string concatenation in loops.
- LINQ is fine almost everywhere; replace it in a measured hot loop with a `for`.
- `sealed` classes, `readonly struct` for small value types, `FrozenDictionary` for read-only lookups built once.
- Avoid boxing and closures capturing in hot lambdas (`static` lambdas).

## Serialization and HTTP

- Use System.Text.Json source generation (`JsonSerializerContext`) when startup or allocation cost shows in a profile and the app is AOT-bound.
- Response compression and output cache: `dotnet-caching` (`references/output-cache.md`); pagination and field selection before compression.
- Return `Results.Stream` for large files instead of buffering.

## Startup and deployment

- `PublishReadyToRun` cuts JIT time at the cost of size; useful for cold-start containers.
- Native AOT needs no unsupported reflection (EF Core, some serializers and libraries); verify the dependency list before choosing it. Never switch to AOT only for speed on a long-running API.
- Server GC is the default for ASP.NET Core; in a small container, measure `DOTNET_gcServer`, `DOTNET_GCHeapHardLimit` and CPU limits instead of guessing.

## Leaks

Typical causes: static collections that only grow, event handlers never unsubscribed, unbounded caches, `HttpClient` created per call, undisposed `IDisposable`. Take two `dotnet-gcdump` snapshots under load and compare the retained types.
