---
name: dotnet-performance
description: "Trigger: performance, slow endpoint, benchmark, BenchmarkDotNet, allocations, GC, memory leak, dotnet-counters, dotnet-trace, profiling, optimize. Measure-first .NET performance work."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Activation Contract

- A request, handler or job is reported slow, memory-hungry or CPU-bound.
- Asked to optimize, reduce allocations, or compare two implementations.
- Choosing a performance technique (Span, pooling, compiled queries, Native AOT, ReadyToRun).

## Hard Rules

- No optimization without a measurement before and after, recorded in the PR: metric, tool, numbers, machine. A change that does not move the number is reverted.
- Find the bottleneck first: a trace or metric from the running app (`dotnet-counters`, `dotnet-trace`, OpenTelemetry from `dotnet-logging`). Most slowness is I/O (queries, HTTP calls), not C#.
- Micro-benchmarks use BenchmarkDotNet with `[MemoryDiagnoser]`, in a separate console project, built and run in Release (`dotnet run -c Release`). Never benchmark in Debug, in a unit test, or with a debugger attached.
- Benchmark code is not production code: it lives in `tests/` or `benchmarks/` and is not run by the test suite.
- Never optimize for allocations or speed in code that is not on a measured hot path; readability wins elsewhere.
- Data access first: `AsNoTracking`, projections to DTOs, no N+1, pagination, indexes. Compiled queries and compiled models only when a measurement shows EF overhead (see `dotnet-ef`).
- Never trade correctness, security or the project conventions for speed: explicit types, no call as an argument of another call, `TimeProvider`, `CancellationToken` passed through.
- Native AOT and ReadyToRun are decisions with trade-offs (reflection, EF Core and library support), never defaults.

## Decision Gates

| Symptom | First tool | Typical fix |
|---|---|---|
| Endpoint slow | Trace of one request | Query, N+1, missing index, outgoing call; see `dotnet-ef`, `dotnet-postgres` |
| Same read repeated | Metric hit rate | `dotnet-caching` |
| High CPU | `dotnet-trace` + flame graph | Fix the hot method; then benchmark it |
| High memory, many GCs | `dotnet-counters` (gc-heap-size, gen-2-gc-count), `dotnet-gcdump` | Cut allocations, fix a leak (static refs, event handlers, unbounded caches) |
| Two implementations to compare | BenchmarkDotNet | Keep the winner; commit the benchmark |
| Slow startup | Trace startup, `PublishReadyToRun` | Trim work at start; consider ReadyToRun/AOT |
| Large responses | Response size metric | Compression, pagination, field selection |

## Execution Steps

1. State the goal as a number (p95 under 200 ms, under 50 MB per request).
2. Measure the baseline in the closest-to-production setup available; record it.
3. Locate the cost with the tool of the gate row; change one thing.
4. Re-measure with the same method; keep only a change that improves it beyond noise.
5. Add a regression guard where cheap (a benchmark kept in `benchmarks/`, an alert, an assertion on query count).

## Output Contract

- Goal, baseline, tool and method, change, after-numbers, in one table.
- The reverted attempts that did not help.
- Any trade-off accepted (readability, memory vs CPU) and where the guard lives.

## References

- `references/measuring.md`: BenchmarkDotNet setup and rules, `dotnet-*` diagnostic tools, verified versions.
- `references/optimizations.md`: allocations, async, EF, serialization, startup techniques and when each applies.
