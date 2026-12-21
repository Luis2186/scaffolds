---
name: dotnet-logging
description: "Serilog + OpenTelemetry structured logging and distributed tracing for .NET. Trigger: logging, tracing, correlation IDs, canonical log line, wide event, request logging, observability, Seq."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.2"
---

## When to Use

- Setting up Serilog for structured logging
- Adding correlation IDs for request tracing
- Configuring OpenTelemetry for distributed tracing
- Creating logging decorators for CQRS pipeline
- Adding a canonical log line: one summary event per request, job or message
- Setting up Seq (dev) or production log sinks

---

## Critical Rules

```
✅ Serilog for ALL logging — NOT Microsoft.Extensions.Logging directly
✅ Structured logging — ALWAYS use message templates with named parameters (never string interpolation)
✅ Seq for local development (free individual tier)
✅ OpenTelemetry for production observability
✅ Correlation IDs on every request (propagated through async context)
✅ ONE canonical log line per unit of work (request, job, message) — code adds fields to it instead of writing more lines
✅ Log at appropriate levels: Information for flow, Warning for expected failures, Error for unexpected
✅ CQRS logging via decorator — NOT inside handlers
✅ Correlation and trace IDs flow via OpenTelemetry context — do NOT propagate manually alongside OTel
✅ Redact PII in request/response logging (IHttpLoggingInterceptor + DelegatingHandler header allowlist)
✅ One unified logging+tracing pipeline (Serilog sink + OTel exporter) — NOT ad-hoc Console.WriteLine
❌ NEVER: String interpolation in log messages ($"User {userId}" — loses structured data)
❌ NEVER: Log sensitive data (passwords, tokens, personal data, PII)
❌ NEVER: Log at Debug level in production
❌ NEVER: Swallow exceptions without logging
```

---

## Serilog Setup

```csharp
// Program.cs
builder.Host.UseSerilog((context, loggerConfiguration) =>
{
    loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .Enrich.WithMachineName()
        .Enrich.WithEnvironmentName()
        .Enrich.WithProperty("Application", "MyApp");
});

// Middleware (AFTER UseExceptionHandler, BEFORE MapEndpoints)
// It writes the canonical log line of every request — see "Canonical Log Line" below
app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("UserId",
            httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous");
        diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
    };
});
```

### appsettings.json

```json
{
  "Serilog": {
    "Using": ["Serilog.Sinks.Console", "Serilog.Sinks.Seq"],
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft.AspNetCore": "Warning",
        "Microsoft.EntityFrameworkCore": "Warning",
        "System": "Warning"
      }
    },
    "WriteTo": [
      {
        "Name": "Console",
        "Args": {
          "outputTemplate": "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}"
        }
      },
      {
        "Name": "Seq",
        "Args": {
          "serverUrl": "http://localhost:5341"
        }
      }
    ],
    "Enrich": ["FromLogContext", "WithMachineName", "WithEnvironmentName"]
  }
}
```

### appsettings.Production.json

```json
{
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft.AspNetCore": "Warning",
        "Microsoft.EntityFrameworkCore": "Warning"
      }
    },
    "WriteTo": [
      {
        "Name": "Console",
        "Args": {
          "formatter": "Serilog.Formatting.Compact.CompactJsonFormatter, Serilog.Formatting.Compact"
        }
      }
    ]
  }
}
```

---

## Structured Logging (CRITICAL)

```csharp
// ✅ CORRECT — Message template with named parameters
_logger.LogInformation(
    "Processing command {CommandName} for company {CompanyId}",
    commandName, companyId);

_logger.LogWarning(
    "Company {CompanyId} not found during {Operation}",
    companyId, "UpdateCompany");

_logger.LogError(
    exception,
    "Failed to process document {DocumentId} for company {CompanyId}",
    documentId, companyId);

// ❌ WRONG — String interpolation (loses structured data)
_logger.LogInformation($"Processing command {commandName} for company {companyId}");

// ❌ WRONG — Concatenation
_logger.LogInformation("Processing command " + commandName);
```

---

## Canonical Log Line

When a unit of work ends, write ONE event that holds everything needed to answer questions about it. In an incident you filter and group one event per request, instead of joining scattered lines by trace ID. For HTTP, `UseSerilogRequestLogging` already writes this event (`RequestMethod`, `RequestPath`, `StatusCode`, `Elapsed`), also when the request throws. Code only adds fields to it:

```csharp
// Program.cs — fields every request has
app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        // Route template, not the raw path: /orders/{id} groups, /orders/42 does not
        diagnosticContext.Set("Endpoint",
            (httpContext.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched");
        diagnosticContext.Set("UserId",
            httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous");
    };
});

// Handler — a field only this code knows (IDiagnosticContext comes from the constructor)
diagnosticContext.Set("ItemCount", command.Items.Count);

// Fields every command has (Command, ErrorCode) come from the CQRS Logging Decorator below
```

Field names are a contract: PascalCase, stable, one meaning each, listed in the project's conventions. Jobs and message consumers write their own line — see [references/canonical-log-line.md](references/canonical-log-line.md).

---

## Correlation ID Middleware

```csharp
internal sealed class CorrelationIdMiddleware
{
    private const string CorrelationIdHeader = "X-Correlation-Id";
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[CorrelationIdHeader]
            .FirstOrDefault() ?? Guid.NewGuid().ToString();

        context.Items[CorrelationIdHeader] = correlationId;
        context.Response.Headers[CorrelationIdHeader] = correlationId;

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await _next(context);
        }
    }
}

// Registration (early in pipeline)
app.UseMiddleware<CorrelationIdMiddleware>();
```

---

## CQRS Logging Decorator

The decorator adds the command to the canonical log line instead of writing its own lines:

```csharp
// Already defined in dotnet-cqrs skill — reference pattern:
internal sealed class LoggingCommandHandler<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    IDiagnosticContext diagnosticContext)
    : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> Handle(
        TCommand command, CancellationToken cancellationToken)
    {
        diagnosticContext.Set("Command", typeof(TCommand).Name);

        var result = await inner.Handle(command, cancellationToken);

        if (result.IsFailure)
        {
            diagnosticContext.Set("ErrorCode", result.Error.Code);
        }

        return result;
    }
}
```

`IDiagnosticContext` collects only inside `UseSerilogRequestLogging`: outside a request, `Set` records nothing. So the job or consumer that sends a command puts the returned `Result` on its own canonical line, and a failure is never lost (references/canonical-log-line.md).

---

## OpenTelemetry Setup

> **Package**: `AddNpgsql()` on the tracer builder requires the `Npgsql.OpenTelemetry` NuGet package — it will not compile without it. Full package list: see [references/opentelemetry.md](references/opentelemetry.md#nuget-packages).

```csharp
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource
        .AddService("MyApp"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddEntityFrameworkCoreInstrumentation()
        .AddNpgsql()          // requires NuGet: Npgsql.OpenTelemetry
        .AddSource(MassTransit.Logging.DiagnosticHeaders.DefaultListenerName)
        .AddOtlpExporter())
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddOtlpExporter());
```

---

## Log Levels Guide

```
Verbose/Debug → Detailed diagnostic info (ONLY in development)
Information   → Normal flow: "Processing command", "Company created"
Warning       → Expected failures: "Company not found", "Validation failed"
Error         → Unexpected failures: exceptions, infrastructure failures
Fatal         → App cannot continue: startup failures, unrecoverable errors
```

### When to Use Each

```csharp
// Information — normal business flow
_logger.LogInformation("Company {CompanyId} created successfully", companyId);

// Warning — expected business failure (not an exception)
_logger.LogWarning("Duplicate RUT {Rut} attempted for company creation", rut);

// Error — unexpected failure with exception
_logger.LogError(exception, "Failed to save company {CompanyId}", companyId);

// Fatal — application cannot continue
_logger.LogCritical(exception, "Database connection lost, shutting down");
```

---

## .NET Aspire Integration

```csharp
// When using .NET Aspire, telemetry is pre-configured
builder.AddServiceDefaults();  // Adds logging, tracing, metrics, health checks

// Aspire dashboard provides:
// - Structured logs (replaces Seq for dev)
// - Distributed traces
// - Metrics dashboards
// - Resource monitoring
```

---

## Decision Gates

```
Local development logging?                    → Serilog + Seq (free individual)
Production logging?                           → Serilog + Console (JSON) → log aggregator
Distributed tracing across services/modules?  → OpenTelemetry spans (references/opentelemetry.md)
Custom span for a business operation?         → ActivitySource + Activity (references/opentelemetry.md)
One summary event per request?               → UseSerilogRequestLogging + IDiagnosticContext.Set
Summary event for a job or message consumer?  → Canonical line in finally (references/canonical-log-line.md)
Request correlation?                          → CorrelationIdMiddleware + LogContext
CQRS pipeline logging?                        → Logging decorator via Scrutor
Using .NET Aspire?                            → Aspire dashboard replaces Seq for dev
Performance monitoring?                       → OpenTelemetry metrics (WithMetrics)
Log inbound HTTP with PII redaction?          → AddHttpLogging + IHttpLoggingInterceptor (references/http-logging.md)
Log outbound HttpClient calls?                → DelegatingHandler with header allowlist (references/http-logging.md)
```

---

## Anti-Patterns

```
❌ String interpolation in log messages: $"User {userId}" (loses structured data)
❌ Logging sensitive information (passwords, tokens, SSNs, PII)
❌ Debug-level logging in production
❌ Not including correlation IDs (impossible to trace requests)
❌ Swallowing exceptions without logging
❌ Using Console.WriteLine instead of ILogger
❌ Logging inside tight loops (performance killer)
❌ Not enriching logs with context (user, operation, module)
❌ Several "step done" lines per request instead of fields on the canonical line
❌ Raw paths or unbounded values (ids, free text) as grouping fields on the canonical line
❌ Multiple disconnected pipelines (Console.WriteLine + ILogger + manual trace IDs)
❌ Logging request/response bodies in production without PII redaction
❌ Including PII or credentials in OpenTelemetry span attributes
```

---

## References

- `references/opentelemetry.md` — Full OTel setup: ActivitySource/Activity custom spans, instrumentation map (Npgsql, Redis, MassTransit, MongoDB), OTLP exporter config for Jaeger and Seq, resource attributes, span best practices.
- `references/canonical-log-line.md` — Canonical log line: required fields, line for jobs and message consumers, queries, pitfalls.
- `references/http-logging.md` — AddHttpLogging + HttpLoggingOptions, IHttpLoggingInterceptor for PII redaction, per-endpoint disable/override, DelegatingHandler for outbound HttpClient logging with header redaction.
