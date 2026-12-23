# Scheduling libraries

Versions checked on nuget.org 2026-12-23. Add them to `Directory.Packages.props`; the templates target `net10.0`.

| Library | Latest stable | Targets | License | Use when |
|---|---|---|---|---|
| Quartz.NET (`Quartz.Extensions.Hosting`) | 4.10.0 | net10.0 | Apache-2.0 (nuspec) | Cron triggers, calendars, misfire rules, clustered ADO.NET store (PostgreSQL) |
| Hangfire (`Hangfire.Core` + `Hangfire.AspNetCore` + `Hangfire.PostgreSql`) | Core 1.8.25 | netstandard2.0 / net8+ | Core is open source (LGPL-3.0 per hangfire.io); Hangfire Pro is commercial | Fire-and-forget and delayed jobs from request code, retries, built-in dashboard |
| TickerQ | 11.6.1 | net10.0 | Check `LICENSE.md` in the package before adopting | EF Core based, attribute-declared cron/time tickers, dashboard; younger project |
| `BackgroundService` only | in the SDK | any | MIT | Simple interval or queue; no persistence needed |

Sources: nuget.org/packages/Quartz, /Hangfire.Core, /TickerQ; quartz-scheduler.net/documentation; hangfire.io/pro (commercial tier) and docs.hangfire.io.

## Rules of thumb

- Choose a library only when a job must survive a restart, retry with a schedule, run on cron, or be visible in a dashboard. Otherwise a `BackgroundService` is less code and fewer moving parts.
- Persistent stores need a schema and migration owner; the job store is production data. Put it in its own schema.
- Several instances: Quartz `AddQuartz` with `UsePersistentStore(... UsePostgres ...)` and `UseClustering()`; Hangfire locks through its storage. Without that, every instance runs the job.
- Jobs take arguments that can be serialized (ids, not entities) and open their own scope.
- Dashboards (Hangfire, TickerQ) are admin surfaces: put them behind an authorization policy (`dotnet-auth`), never public.
- Time in job logic comes from `TimeProvider`; the library's trigger time is separate.

## Quartz minimal registration

```csharp
services.AddQuartz(quartz =>
{
    JobKey key = new("expire-orders");
    quartz.AddJob<ExpireOrdersJob>(options => options.WithIdentity(key));
    quartz.AddTrigger<ExpireOrdersJob>(trigger => trigger
        .ForJob(key)
        .WithCronSchedule("0 0/5 * * * ?"));
});
services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);
```

`WaitForJobsToComplete = true` lets running jobs finish inside the shutdown timeout. Checked against the Quartz 4.x hosted-services and DI integration docs (2026-12).
