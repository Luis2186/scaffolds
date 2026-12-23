# Measuring

Sources (read 2026-12): benchmarkdotnet.org (getting started, baselines, parameters), learn.microsoft.com/dotnet/core/diagnostics (dotnet-counters, dotnet-trace, dotnet-gcdump). BenchmarkDotNet 0.15.8 is the latest stable on nuget.org (2026-12-23); 0.16.0 is preview only. 0.15.7 added analyzers that flag invalid benchmark declarations.

## Benchmark project

Separate console project `benchmarks/App.Template.Benchmarks`, not in the test run. Versions go in `Directory.Packages.props`.

```csharp
[MemoryDiagnoser]
public class SlugBenchmarks
{
    private string _title = string.Empty;

    [Params(16, 256)]
    public int Length { get; set; }

    [GlobalSetup]
    public void Setup() => _title = new string('a', Length);

    [Benchmark(Baseline = true)]
    public string WithRegex() => SlugRegex.Convert(_title);

    [Benchmark]
    public string WithSpan() => SlugSpan.Convert(_title);
}
```

`Program.cs`: `BenchmarkRunner.Run<SlugBenchmarks>();`, then `dotnet run -c Release`.

Rules:
- Compare against a `Baseline = true` method; read the Ratio and `Allocated` columns, not only Mean.
- Return or consume the result, or the JIT removes the work.
- Representative inputs with `[Params]`; keep setup out of the measured method (`[GlobalSetup]`).
- A micro-benchmark proves the method; only a trace or load test proves the endpoint.
- Do not benchmark code that does I/O; benchmark the CPU part, and measure I/O in the app.
- Commit the benchmark that justified an optimization, not its result files.

## Diagnostic tools (install as global or local tools; do not add them to the solution)

| Tool | Use |
|---|---|
| `dotnet-counters monitor -p <pid>` | Live runtime and ASP.NET metrics: CPU, GC counts, heap size, request rate, thread-pool queue |
| `dotnet-trace collect -p <pid>` | CPU sampling trace; open in PerfView, Speedscope or Visual Studio |
| `dotnet-gcdump collect -p <pid>` | Heap snapshot to find what retains memory |
| `dotnet-dump` | Crash or hang analysis |
| OpenTelemetry traces and metrics | The production source of truth (`dotnet-logging`) |

Thread-pool starvation shows as a growing queue length with low CPU: look for sync-over-async (`.Result`, `.Wait()`, `GetAwaiter().GetResult()`) first.

## Load tests

For endpoint-level numbers use a load tool (k6, NBomber) against a Release build with a production-like database; warm up first, and report percentiles (p50, p95, p99), not averages.
