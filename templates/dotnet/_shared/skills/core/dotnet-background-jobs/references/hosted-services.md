# Hosted services

Sources (read 2026-12): learn.microsoft.com/dotnet/core/extensions/timer-service, /queue-service, /scoped-service, /generic-host (shutdown timeout, start/stop order).

## PeriodicTimer worker

```csharp
internal sealed class ExpiredOrdersCleaner(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ExpiredOrdersCleaner> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Interval, timeProvider);

        // WaitForNextTickAsync returns false after the timer is disposed and throws when the token is cancelled.
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            ExpireOrdersHandler handler = scope.ServiceProvider.GetRequiredService<ExpireOrdersHandler>();
            await handler.HandleAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // One failed tick must not stop the service.
            logger.LogError(exception, "Expired orders cleanup failed");
        }
    }
}
```

`PeriodicTimer` skips ticks while the body runs: no overlap, no catch-up. `new PeriodicTimer(period, timeProvider)` lets `FakeTimeProvider.Advance(...)` fire a tick in a test.

## Channel worker

```csharp
internal sealed class EmailQueue
{
    private readonly Channel<EmailJob> _channel = Channel.CreateBounded<EmailJob>(
        new BoundedChannelOptions(capacity: 100)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
        });

    public ValueTask EnqueueAsync(EmailJob job, CancellationToken cancellationToken) =>
        _channel.Writer.WriteAsync(job, cancellationToken);

    public IAsyncEnumerable<EmailJob> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
```

Register `EmailQueue` as a singleton. The worker is a `BackgroundService` that does `await foreach (EmailJob job in queue.ReadAllAsync(stoppingToken))`, opens a scope and a try/catch per job (as in `RunOnceAsync`). With `Wait`, a full queue slows the producer (back-pressure) instead of eating memory. The queue is lost on crash: anything that must not be lost goes to the outbox (`dotnet-messaging`) or a library.

## Shutdown and start order

- Stop signal cancels `stoppingToken`; the host waits up to `HostOptions.ShutdownTimeout` (default 30 s) for every service, then continues stopping. Raise it with `services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(60))` only for a measured need; in Kubernetes keep it below `terminationGracePeriodSeconds`.
- `StartAsync` runs in registration order and blocks start of the next one; stop runs in reverse. Never do long work in `StartAsync`; `ExecuteAsync` runs after its first `await`.
- On cancellation, finish the current item or leave it retryable; do not start a new one.

## Tests

```csharp
FakeTimeProvider time = new();
ExpiredOrdersCleaner service = new(scopeFactory, time, logger);
await service.StartAsync(CancellationToken.None);
TimeSpan interval = TimeSpan.FromMinutes(5);
time.Advance(interval);
// assert the handler ran, then:
await service.StopAsync(CancellationToken.None);
```

`FakeTimeProvider` is in `Microsoft.Extensions.TimeProvider.Testing` (add to `Directory.Packages.props`, test project only). Assertions that wait for the loop should poll with a timeout, not `Task.Delay`.
