# Suite Performance — measured criteria

A slow suite is a correctness problem: nobody runs what takes twenty minutes. These are the rules
that survived measurement on a 1196-test .NET 10 / PostgreSQL suite, with the numbers they produced.

## Profile before tuning

Never optimise from a hunch. Aggregate per-class durations first:

```bash
dotnet test <proj> --logger "trx;LogFileName=api.trx" --results-directory ./trx
```

Then sum `UnitTestResult/@duration` by class. On the suite above, 70% of test-seconds lived in 22 of
113 classes — every one of them starting its own container and migrating from scratch. Two days of
tuning the other 91 would have bought nothing.

Note the metric's trap: under parallelism, total test-seconds (2588 s) far exceeds wall clock
(394 s), because contention inflates every measurement. Use it to RANK classes, not to predict a
saving.

## One container per assembly, one database per class

The old advice — one container per run behind `ICollectionFixture`, everything serialized — costs
you parallelism, which is the larger prize. The shape that wins:

1. One `PostgreSqlContainer` per test assembly, behind a `Lazy<Task<T>>`.
2. One migrated **template** database, built once by booting the real host so migrations and seed
   run exactly as production runs them.
3. Every test class takes `IClassFixture<TFactory>` and gets a FRESH database via
   `CREATE DATABASE <clone> TEMPLATE <template>` — a filesystem copy, not a migration.

Migrating from scratch per class is the single most expensive thing a .NET suite does: it is EF
model building and SQL generation, so it burns CPU, not disk. Cloning skips all of it.

Measured: 7 m 22 s → 5 m 44 s on the same 1196 tests, with every class isolated.

## Run the ASSEMBLIES in parallel too

Tuning inside one assembly hits a ceiling fast. The cheaper win is that a solution has many test
assemblies and each is already an isolated process with its own container — yet the usual runner
walks them one at a time.

Running them concurrently with a small cap, longest first, costs nothing in isolation or coverage:

    11.7 min sequential  →  6 m 45 s at 4 concurrent (build included)

The heaviest assembly becomes the floor and every other one disappears into its shadow. On this
suite the big one went from 384 s alone to 394 s with 32 assemblies beside it — a 10-second toll for
five minutes saved. Cap the concurrency (containers and CPU are finite) and capture each assembly's
output to its own file so failures stay readable.

Check where the time actually goes before assuming the database is at fault: sampling here showed
Postgres at 0–22% CPU while the host sat at ~74%. The cost was 113 application-host boots, not
queries.

## A test database is not durable

Nothing in it outlives the process, so durability is pure cost — every migration and every clone
waits on the disk for a guarantee no one will ever use.

```
-c fsync=off -c synchronous_commit=off -c full_page_writes=off
```

A tmpfs data directory is the frequently-cited next step. It was measured here and made the suite
SLOWER (7 m 02 s vs 6 m 34 s) under Docker Desktop, where the container filesystem already lives in
a VM. Measure it on your own host before adopting it.

## Connection budget, or the suite dies on 53300

Npgsql pools are keyed by connection string and **outlive the host that created them**. A suite with
a database per class therefore accumulates one pool per class. With PostgreSQL's default
`max_connections=100`, the run collapses with `53300: too many clients already` — 843 failures that
look like a product bug and are not.

Two settings, both required:

- Raise the server ceiling (`-c max_connections=500`) on the test container.
- Cap `MaxPoolSize` per host and set a short `ConnectionIdleLifetime` so a finished class gives its
  connections back. The production budget (dozens per host) assumes one host per database and is the
  wrong number here.

**Never call `NpgsqlConnection.ClearAllPools()` in a parallel suite.** It is process-wide: one class
clearing pools kills the live connections of every other host running beside it. Terminate only the
template's backends (`pg_terminate_backend ... WHERE datname = '<template>'`) and open the
maintenance connection with `Pooling=false` so it leaves nothing behind.

Serialize the clone itself (a `SemaphoreSlim(1,1)`): PostgreSQL refuses to copy a database any other
session is connected to, so concurrent clones make each other fail. Dropping the semaphore measured
36 s faster and flaky — not a trade worth taking.

## Two knobs that did NOT help

Measure these rather than adopting them; both are widely recommended and both lost here.

- **tmpfs for the data directory**: slower (7 m 02 s vs 6 m 34 s) under Docker Desktop, where the
  container filesystem already lives in a VM.
- **`parallelAlgorithm: aggressive`**: starves a suite whose tests each boot an application host.
  Runtime went from 6 m 29 s to over 10 minutes, with individual tests logged as long-running at nine
  minutes. Aggressive suits cheap async tests, not heavy ones.

Console output is worth taming though: unrestricted, the test hosts printed 212k lines of SQL per
run. Restrict the CONSOLE SINK only — leave log levels alone, so anything asserting on `ILogger`
still sees every event.

## What stays serial

Parallel by default. A class returns to a serialized collection only when it genuinely shares state,
and the collection definition must say WHICH state:

- It provisions a second tenant/shop into shared tables.
- It asserts a process-wide counter (a global throttle, a static cache).

Everything else — including tests that mutate their own schema destructively — is safe once it owns
its own cloned database.

## One declaration for the container

A suite that writes `new PostgreSqlBuilder("postgres:16")` in 88 places has no criterion for how a
test database is configured; it has 88 of them, and no single edit can tune any of it. Put the image
and the server settings in ONE shared test-support project and build every fixture from there.

## xUnit v2 → v3 migration notes

Measured on a 34-project solution (.NET 10 SDK 10.0.301, xunit.v3 4.0.0).

**Packages.** `xunit` + `xunit.runner.visualstudio` → `xunit.v3`. Remove `Microsoft.NET.Test.Sdk`
and `coverlet.collector`: both are VSTest components, and Test.Sdk silently supplies the entry point
that masks the real requirement. Every test project needs `<OutputType>Exe</OutputType>` — in v3 the
test assembly IS the runner.

**Code changes, all mechanical.**

- `IAsyncLifetime` now returns `ValueTask`, and inherits `DisposeAsync` from `IAsyncDisposable`.
  Rewrite `Task InitializeAsync()`/`Task DisposeAsync()` to `ValueTask`, and wrap Task-returning
  expression bodies: `=> fixture.ResetAsync()` becomes `=> new(fixture.ResetAsync())`.
- An explicit `Task IAsyncLifetime.DisposeAsync()` on a `WebApplicationFactory` subclass no longer
  compiles and is no longer needed — the base already implements `IAsyncDisposable`.
- `TheoryData<T1,T2>` enumerates `TheoryDataRow<T1,T2>`; `row[0]` becomes `row.Data.Item1`.
- v3 introduces `Xunit.TestResult`, which collides with NetArchTest's. Alias it once, globally.

**xUnit1051** (`use TestContext.Current.CancellationToken`) fires on every call that accepts a token
— thousands of them. Do NOT suppress it and do NOT rewrite by regex: the analyzer ships a Roslyn
code fix, so `dotnet format analyzers <sln> --diagnostics xUnit1051 --severity info` applies it
correctly. It reflows lines, so follow with `dotnet format style --diagnostics IDE0055 IDE0300`.

**`dotnet test` may not work at all.** The .NET 10 SDK dropped VSTest mode for MTP, so v3 requires
the MTP runner (`"test": { "runner": "Microsoft.Testing.Platform" }` in `global.json`). On SDK
10.0.301 that mode discovers ZERO tests — reproducible on a virgin `dotnet new xunit` project, so
verify it before blaming your suite. Running the test executables directly works and is the native
MTP path; a small script that builds and runs each `bin/<config>/<tfm>/<Project>.exe` replaces
`dotnet test` in CI and in the local gate.

**Filter syntax changes** with it: `dotnet test --filter FullyQualifiedName~X` becomes
`Assembly.exe -class "*X"` (simple filters) or `-filter "/*/*/X/*"` (query language).
