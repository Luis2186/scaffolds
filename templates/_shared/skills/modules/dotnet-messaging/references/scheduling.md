# Scheduling Reference

Options for running the Outbox processor and recurring background jobs in .NET.

---

## Option 1: Plain BackgroundService (no library)

Best for the Outbox processor in a modular monolith. Zero extra dependencies.
See the `OutboxProcessorBackgroundService` example in `SKILL.md`. Several instances can run it: the row
locks of `OutboxProcessor` share the work.

Use when:
- Simple polling interval (every N seconds) is sufficient
- You don't need cron expressions

---

## Option 2: Quartz.NET

Best when you need cron schedules, `[DisallowConcurrentExecution]`, or a job store
(persistence across restarts).

```
NuGet: Quartz, Quartz.Extensions.Hosting
```

### Outbox Processor as a Quartz Job

The job only decides when. `OutboxProcessor` (see `SKILL.md`) owns the transaction, retries and errors.

```csharp
[DisallowConcurrentExecution]  // prevents overlap if a batch takes longer than the interval
internal sealed class ProcessOutboxMessagesJob(OutboxProcessor processor) : IJob
{
    public Task Execute(IJobExecutionContext context)
        => processor.ProcessBatchAsync(context.CancellationToken);
}
```

### Quartz Registration

```csharp
builder.Services.AddQuartz(config =>
{
    // Outbox processor — every 10 seconds
    config.AddJob<ProcessOutboxMessagesJob>(opts =>
        opts.WithIdentity("process-outbox-messages"));

    config.AddTrigger(opts => opts
        .ForJob("process-outbox-messages")
        .WithSimpleSchedule(schedule => schedule
            .WithIntervalInSeconds(10)
            .RepeatForever()));

    // Custom recurring job — daily at 1 AM
    config.AddJob<ExpireContractsJob>(opts =>
        opts.WithIdentity("expire-contracts"));

    config.AddTrigger(opts => opts
        .ForJob("expire-contracts")
        .WithCronSchedule("0 0 1 * * ?"));
});

builder.Services.AddQuartzHostedService(options =>
{
    options.WaitForJobsToComplete = true;
});
```

---

## Option 3: TickerQ

[TickerQ](https://github.com/nickntg/tickerq) is a lighter in-process job scheduler
for .NET — no SQL job store, no Quartz XML config. Good middle ground when Quartz
feels heavy but you still want cron expressions and concurrency control.

```
NuGet: TickerQ
```

Use when:
- Quartz job persistence/clustering is overkill
- You want a simpler API than Quartz
- Single-process deployments only (no distributed locking)

---

## Decision Guide

```
Outbox processor (simple interval)?   → BackgroundService (no library)
Need cron expressions?                → Quartz.NET
Need job persistence across restarts? → Quartz.NET with job store
Want something lighter than Quartz?   → TickerQ
Recurring job on several instances?   → Quartz.NET + clustered job store OR distributed lock
```
