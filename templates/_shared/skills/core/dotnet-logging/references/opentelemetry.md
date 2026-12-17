# OpenTelemetry — Deep Reference

## NuGet Packages

```bash
dotnet add package OpenTelemetry.Exporter.OpenTelemetryProtocol
dotnet add package OpenTelemetry.Extensions.Hosting
dotnet add package OpenTelemetry.Instrumentation.AspNetCore
dotnet add package OpenTelemetry.Instrumentation.Http
dotnet add package OpenTelemetry.Instrumentation.Runtime
dotnet add package Npgsql.OpenTelemetry
dotnet add package OpenTelemetry.Instrumentation.StackExchangeRedis
```

## Full Setup — Tracing + Metrics

```csharp
builder.Services
    .AddOpenTelemetry()
    .ConfigureResource(resource => resource
        .AddService(
            serviceName: "OrderService",
            serviceVersion: "1.0.0"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddNpgsql()                    // PostgreSQL via Npgsql.OpenTelemetry
        .AddRedisInstrumentation()      // StackExchange.Redis
        .AddEntityFrameworkCoreInstrumentation()
        .AddSource(MassTransit.Logging.DiagnosticHeaders.DefaultListenerName)
        .AddOtlpExporter())
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddOtlpExporter());
```

## Resource Attributes (service identity)

```csharp
.ConfigureResource(resource => resource
    .AddService(
        serviceName: builder.Configuration["ServiceName"]!,
        serviceVersion: Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion))
```

## OTLP Exporter Config (appsettings.json)

```json
// → Jaeger
{
  "OTEL_EXPORTER_OTLP_ENDPOINT": "http://localhost:4318",
  "OTEL_EXPORTER_OTLP_PROTOCOL": "http/protobuf"
}

// → Seq
{
  "OTEL_EXPORTER_OTLP_ENDPOINT": "http://localhost:5341/ingest/otlp/v1/traces",
  "OTEL_EXPORTER_OTLP_PROTOCOL": "http/protobuf",
  "OTEL_EXPORTER_OTLP_HEADERS": "X-Seq-ApiKey=<your-api-key>"
}
```

## Custom Spans via ActivitySource

```csharp
// Define a shared ActivitySource (register as singleton)
public static class Telemetry
{
    public static readonly ActivitySource Source = new("MyApp.Orders", "1.0.0");
}

// Register the source with OTel pipeline
.WithTracing(tracing => tracing
    .AddSource(Telemetry.Source.Name)
    // ... other instrumentation
    .AddOtlpExporter())

// Use in application code
public async Task<Result> ProcessOrderAsync(Guid orderId)
{
    using var activity = Telemetry.Source.StartActivity("ProcessOrder");
    activity?.SetTag("order.id", orderId.ToString());

    try
    {
        var result = await _repository.SaveAsync(orderId);
        activity?.SetStatus(ActivityStatusCode.Ok);
        return result;
    }
    catch (Exception ex)
    {
        activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
        activity?.RecordException(ex);
        throw;
    }
}
```

## Custom Span via TracerProvider (when DI not available)

```csharp
public class OpenTelemetryEmailService(IEmailService inner) : IEmailService
{
    public async Task SendAsync(EmailRequest request, CancellationToken ct)
    {
        var tracer = TracerProvider.Default.GetTracer("MailKit");
        using var span = tracer.StartActiveSpan("MailKit.SendEmail");
        span.SetAttribute("email.subject", request.Subject);

        try
        {
            await inner.SendAsync(request, ct);
            span.SetStatus(Status.Ok);
        }
        catch (Exception ex)
        {
            span.SetStatus(Status.Error.WithDescription(ex.Message));
            throw;
        }
    }
}
```

## Instrumentation Map

| Source | Package / Method |
|--------|-----------------|
| ASP.NET Core requests | `AddAspNetCoreInstrumentation()` |
| Outbound HttpClient | `AddHttpClientInstrumentation()` |
| PostgreSQL / Npgsql | `AddNpgsql()` — pkg `Npgsql.OpenTelemetry` |
| Redis | `AddRedisInstrumentation()` — pkg `OpenTelemetry.Instrumentation.StackExchangeRedis` |
| EF Core | `AddEntityFrameworkCoreInstrumentation()` |
| MassTransit / RabbitMQ | `AddSource(MassTransit.Logging.DiagnosticHeaders.DefaultListenerName)` |
| MongoDB | `AddSource("MongoDB.Driver.Core.Extensions.DiagnosticSources")` |
| Runtime metrics | `AddRuntimeInstrumentation()` |

## Exporter Comparison

| Backend | Strengths | Notes |
|---------|-----------|-------|
| Jaeger | Traces only, free OSS, no auth built-in | Best for pure trace visualization |
| Seq | Logs + traces in one UI, free individual tier | Create separate API keys for logs vs traces |
| Prometheus + Grafana | Metrics focused, powerful dashboards | Metrics export only |

## Custom Span Best Practices

```
✅ Be selective — focus on important business operations
✅ Consistent kebab-case naming for span names and attribute keys
✅ Add meaningful attributes (entity IDs, operation context)
✅ Always record exceptions: activity?.RecordException(ex)
✅ Set status explicitly: ActivityStatusCode.Ok / Error
✅ Use parent-child span hierarchies for nested operations
❌ Never include PII or credentials in span attributes
❌ Do not create spans in tight loops (hot paths)
```

## Logging Level Filter for OTel Namespace

```json
{
  "Serilog": {
    "MinimumLevel": {
      "Override": {
        "OpenTelemetry": "Debug"
      }
    }
  }
}
```
