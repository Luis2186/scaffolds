# Health Checks

Production-ready health check setup for ASP.NET Core. Style-neutral — applies to both Minimal API and Controller projects.

## Why health checks matter

Kubernetes liveness/readiness probes, load balancers, and on-call dashboards all rely on health endpoints. Without them:
- Load balancers route traffic to broken instances.
- Database connection failures are invisible until users report errors.
- Background consumers stop silently.

## Packages

```xml
<!-- Built-in — no extra package needed for basic checks -->
<PackageReference Include="Microsoft.Extensions.Diagnostics.HealthChecks" />

<!-- Postgres + EF Core -->
<PackageReference Include="AspNetCore.HealthChecks.NpgSql" />
<PackageReference Include="Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore" />

<!-- Optional: Redis, MongoDB, RabbitMQ (add when the project uses them) -->
<!-- <PackageReference Include="AspNetCore.HealthChecks.Redis" /> -->
<!-- <PackageReference Include="AspNetCore.HealthChecks.MongoDb" /> -->
<!-- <PackageReference Include="AspNetCore.HealthChecks.Rabbitmq" /> -->
```

## Registration (per module, then Host)

Each module registers its own checks in `Add{Module}Module(...)`:

```csharp
// {RootNamespace}.Modules.Sales.Infrastructure/SalesInfrastructureExtensions.cs
public static IServiceCollection AddSalesInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
{
    var connectionString = configuration.GetConnectionString("SalesDb")!;

    services
        .AddHealthChecks()
        .AddDbContextCheck<SalesDbContext>(
            name: "sales-database",
            failureStatus: HealthStatus.Unhealthy,
            tags: ["database", "ready"])
        .AddNpgSql(
            connectionString: connectionString,
            name: "sales-postgres",
            failureStatus: HealthStatus.Unhealthy,
            tags: ["database", "ready"]);

    return services;
}
```

- `AddDbContextCheck<T>` — verifies that the EF Core `DbContext` can connect. Catches misconfiguration that raw connection checks miss.
- `AddNpgSql` — verifies the PostgreSQL server is alive and accepting connections.
- Tags drive which checks appear on each endpoint (see mapping below).

## Custom test query for DbContextCheck

When you need a meaningful smoke-test beyond "can connect":

```csharp
services.AddHealthChecks()
    .AddDbContextCheck<SalesDbContext>(
        name: "sales-database",
        customTestQuery: async (ctx, ct) =>
            await ctx.Orders.AnyAsync(ct));
```

## Custom IHealthCheck

Implement `IHealthCheck` for anything not covered by a NuGet package (disk space, external API ping, license validity, etc.):

```csharp
public sealed class DiskSpaceHealthCheck(string path, long minFreeBytes) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var drive = new DriveInfo(path);

        if (!drive.IsReady)
            return Task.FromResult(HealthCheckResult.Unhealthy("Disk is not ready."));

        var free = drive.AvailableFreeSpace;

        return Task.FromResult(free < minFreeBytes
            ? HealthCheckResult.Degraded($"Low disk space. Free bytes: {free}.")
            : HealthCheckResult.Healthy($"Disk space OK. Free bytes: {free}."));
    }
}

// Registration
services.AddHealthChecks()
    .AddCheck("disk-space",
        instance: new DiskSpaceHealthCheck(path: "/", minFreeBytes: 500_000_000),
        tags: ["infrastructure"]);
```

## IHealthCheckPublisher — proactive monitoring

Runs in the background at a configurable interval and acts on health-state changes (log, alert, update a dashboard):

```csharp
public sealed class MonitoringHealthCheckPublisher(
    ILogger<MonitoringHealthCheckPublisher> logger) : IHealthCheckPublisher
{
    private HealthReport? _lastReport;

    public Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        if (_lastReport is null || report.Status != _lastReport.Status)
        {
            logger.LogInformation(
                "Health status changed to {Status} (duration: {Duration})",
                report.Status, report.TotalDuration);
        }

        _lastReport = report;
        return Task.CompletedTask;
    }
}

// Registration
services.AddSingleton<IHealthCheckPublisher, MonitoringHealthCheckPublisher>();
services.Configure<HealthCheckPublisherOptions>(opts =>
{
    opts.Period = TimeSpan.FromSeconds(60);
    opts.Timeout = TimeSpan.FromSeconds(30);
});
```

## Endpoint mapping (Program.cs)

Three endpoints with tag filtering — use them separately in Kubernetes probes:

```csharp
// /health/live — liveness: is the process running?
// Predicate returns false → zero checks run → always 200 if process is alive.
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
}).RequireAuthorization();   // secure in production

// /health/ready — readiness: can the service handle traffic?
// Only checks tagged "ready" run (databases, message brokers, etc.).
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = WriteHealthResponse
}).RequireAuthorization();

// /health — full report: all checks, structured JSON (dev / monitoring tools)
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = WriteHealthResponse
}).RequireAuthorization();
```

### Structured JSON response writer

The default plain-text response is useless for dashboards. Replace it:

```csharp
private static Task WriteHealthResponse(HttpContext context, HealthReport report)
{
    var json = JsonSerializer.Serialize(new
    {
        status   = report.Status.ToString(),
        duration = report.TotalDuration,
        checks   = report.Entries.Select(e => new
        {
            name        = e.Key,
            status      = e.Value.Status.ToString(),
            description = e.Value.Description,
            duration    = e.Value.Duration,
            tags        = e.Value.Tags,
            error       = e.Value.Exception?.Message
        })
    }, new JsonSerializerOptions
    {
        PropertyNamingPolicy          = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition        = JsonIgnoreCondition.WhenWritingNull
    });

    context.Response.ContentType = "application/json";
    return context.Response.WriteAsync(json);
}
```

## Kubernetes probe configuration

```yaml
livenessProbe:
  httpGet:
    path: /health/live
    port: 8080
  initialDelaySeconds: 5
  periodSeconds: 10

readinessProbe:
  httpGet:
    path: /health/ready
    port: 8080
  initialDelaySeconds: 10
  periodSeconds: 15
```

## MassTransit

If the project uses MassTransit, it auto-registers RabbitMQ (or whatever transport) health checks — no extra package needed. Register MassTransit normally and the checks appear under tags `["ready", "masstransit"]`.

## What NOT to do

- Don't expose `/health` or `/health/ready` without `RequireAuthorization()` in production. These endpoints reveal your infrastructure topology.
- Don't add a `DbContextCheck` to the liveness probe — a slow DB query will kill the liveness check and restart pods unnecessarily.
- Don't put long-running queries in custom health checks. Keep `CheckHealthAsync` under 5 seconds.
- Don't skip the JSON response writer — the default "Healthy" string is useless for automated monitoring.
