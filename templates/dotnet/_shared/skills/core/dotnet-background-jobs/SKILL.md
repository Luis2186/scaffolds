---
name: dotnet-background-jobs
description: "Trigger: BackgroundService, hosted service, scheduled job, recurring task, PeriodicTimer, queue worker, Quartz, Hangfire, graceful shutdown. .NET background work: hosted services, scheduling, safe shutdown."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Activation Contract

- Adding work that runs outside a request: a recurring task, a queue consumer, a startup task, a cleanup.
- Choosing between a hosted service and a scheduling library (Quartz.NET, Hangfire, TickerQ).
- Fixing slow shutdown, lost work on deploy, duplicated runs on several instances, or a worker that died silently.

Messages between modules and the outbox belong to `dotnet-messaging`; this skill is the host that runs them.

## Hard Rules

- Derive from `BackgroundService`. `StartAsync` returns fast; the loop lives in `ExecuteAsync`. Never `Task.Run` fire-and-forget from a request.
- Pass `stoppingToken` to every awaited call and exit the loop when it is cancelled. Shutdown waits `HostOptions.ShutdownTimeout` (default 30 s), then kills the process.
- A hosted service is a singleton: take scoped services (`DbContext`, handlers) from `IServiceScopeFactory.CreateAsyncScope()`, one scope per iteration or item. Never inject a `DbContext`.
- Catch exceptions inside the loop, per iteration or per item, and log them with `ILogger`. An escaped exception stops the host (default `BackgroundServiceExceptionBehavior.StopHost`). Never swallow `OperationCanceledException` of the stopping token as an error.
- Tick with `PeriodicTimer` built with the injected `TimeProvider`. Never `System.Threading.Timer` (does not wait for the previous run) and never `Thread.Sleep`. Never `DateTime.UtcNow` (build error).
- Queue work through a bounded `Channel<T>` (`BoundedChannelFullMode.Wait`), never an unbounded one or a static `ConcurrentQueue`.
- A job is idempotent: it can run twice (retry, crash, two instances) with the same result.
- Several instances run the same service: use a clustered store or a distributed lock; never assume a single copy.
- Follow the project conventions: explicit types, no call as an argument of another call, `CancellationToken` passed through.

## Decision Gates

| Need | Action |
|---|---|
| Fixed interval, loses nothing if a tick is skipped | `BackgroundService` + `PeriodicTimer` |
| Work handed over by requests, in memory, may be lost on crash | Bounded `Channel<T>` + worker |
| Must survive restart, retries, cron, dashboard | Library: see `references/libraries.md` |
| Handing over events between modules reliably | Outbox in `dotnet-messaging` |
| Run once at startup before serving | `IHostedService.StartAsync`, short; heavy work in a separate service |
| Several instances | Quartz clustered store, Hangfire storage lock, or `pg_advisory_lock` |

## Execution Steps

1. Pick the row of the gate; write the idempotency rule of the job in one line.
2. Write the service per `references/hosted-services.md` and register with `AddHostedService<T>()` (start order = registration order, stop is reverse).
3. Inject `TimeProvider`; tests advance a `FakeTimeProvider` instead of waiting.
4. Set `HostOptions.ShutdownTimeout` only if the longest item needs more than 30 s.
5. Test: one tick does its work, a failing item does not stop the loop, cancelling stops it, and the job run twice leaves the same state.

## Output Contract

- The service (or job class), its registration, and the one-line idempotency rule.
- Which gate row was chosen, and why a library was or was not needed.
- Tests for tick, per-item failure, cancellation and double run.

## References

- `references/hosted-services.md`: PeriodicTimer worker, channel worker, scope handling, shutdown, tests.
- `references/libraries.md`: Quartz.NET, Hangfire, TickerQ decision table, licenses, verified versions.
