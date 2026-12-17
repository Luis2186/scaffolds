---
name: dotnet-logging
description: "Serilog + OpenTelemetry structured logging and distributed tracing for .NET. Trigger: logging, tracing, correlation IDs, HTTP request/response logging, observability, Seq, Jaeger."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.1"
---

## When to Use

- Setting up Serilog for structured logging
- Adding correlation IDs for request tracing
- Configuring OpenTelemetry for distributed tracing
- Creating logging decorators for CQRS pipeline
- Setting up Seq (dev) or production log sinks

---

## Critical Rules

```
✅ Serilog for ALL logging — NOT Microsoft.Extensions.Logging directly
✅ Structured logging — ALWAYS use message templates with named parameters (never string interpolation)
✅ Seq for local development (free individual tier)
✅ OpenTelemetry for production observability
✅ Correlation IDs on every request (propagated through async context)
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

```csharp
// Already defined in dotnet-cqrs skill — reference pattern:
internal sealed class LoggingCommandHandler<TCommand, TResponse>
    : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    private readonly ICommandHandler<TCommand, TResponse> _inner;
    private readonly ILogger<LoggingCommandHandler<TCommand, TResponse>> _logger;

    public async Task<Result<TResponse>> Handle(
        TCommand command, CancellationToken cancellationToken)
    {
        var commandName = typeof(TCommand).Name;

        _logger.LogInformation("Processing command {CommandName} — {@Command}",
            commandName, command);

        var stopwatch = Stopwatch.StartNew();

        var result = await _inner.Handle(command, cancellationToken);

        stopwatch.Stop();

        if (result.IsFailure)
        {
            _logger.LogWarning(
                "Command {CommandName} failed in {ElapsedMs}ms — {ErrorCode}: {ErrorDescription}",
                commandName, stopwatch.ElapsedMilliseconds,
                result.Error.Code, result.Error.Description);
        }
        else
        {
            _logger.LogInformation(
                "Command {CommandName} completed in {ElapsedMs}ms",
                commandName, stopwatch.ElapsedMilliseconds);
        }

        return result;
    }
}
```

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
❌ Multiple disconnected pipelines (Console.WriteLine + ILogger + manual trace IDs)
❌ Logging request/response bodies in production without PII redaction
❌ Including PII or credentials in OpenTelemetry span attributes
```

---

## References

- `references/opentelemetry.md` — Full OTel setup: ActivitySource/Activity custom spans, instrumentation map (Npgsql, Redis, MassTransit, MongoDB), OTLP exporter config for Jaeger and Seq, resource attributes, span best practices.
- `references/http-logging.md` — AddHttpLogging + HttpLoggingOptions, IHttpLoggingInterceptor for PII redaction, per-endpoint disable/override, DelegatingHandler for outbound HttpClient logging with header redaction.
