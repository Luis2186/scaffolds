# HTTP Request/Response Logging Reference

## Inbound: AddHttpLogging (ASP.NET Core built-in)

```csharp
// Program.cs
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields =
        HttpLoggingFields.RequestMethod |
        HttpLoggingFields.RequestPath |
        HttpLoggingFields.RequestQuery |
        HttpLoggingFields.RequestHeaders |
        HttpLoggingFields.ResponseStatusCode |
        HttpLoggingFields.Duration;

    // Whitelist only safe headers (everything else is excluded)
    options.RequestHeaders.Add("User-Agent");
    options.ResponseHeaders.Add("Content-Type");

    // Body limits (default 32 KB)
    options.RequestBodyLogLimit = 2048;
    options.ResponseBodyLogLimit = 2048;
});

app.UseHttpLogging(); // place after UseExceptionHandler, before MapEndpoints
```

### appsettings.json — activate HttpLogging output

```json
{
  "Serilog": {
    "MinimumLevel": {
      "Override": {
        "Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware": "Information"
      }
    }
  }
}
```

### Environment-specific body logging

```csharp
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields =
        HttpLoggingFields.RequestMethod |
        HttpLoggingFields.RequestPath |
        HttpLoggingFields.ResponseStatusCode |
        HttpLoggingFields.Duration;

    if (builder.Environment.IsDevelopment())
    {
        options.LoggingFields |=
            HttpLoggingFields.RequestBody | HttpLoggingFields.ResponseBody;
        options.RequestBodyLogLimit = 1024 * 32;
        options.ResponseBodyLogLimit = 1024 * 32;
    }
});
```

## IHttpLoggingInterceptor — PII Redaction / Per-request Control

Use to dynamically strip or mask fields before they are written to the log.

```csharp
public sealed class SensitiveDataRedactionInterceptor : IHttpLoggingInterceptor
{
    public ValueTask OnRequestAsync(HttpLoggingInterceptorContext context)
    {
        // Skip body logging on auth endpoints
        if (context.HttpContext.Request.Path.StartsWithSegments("/api/auth"))
        {
            context.LoggingFields = HttpLoggingFields.None;
            return ValueTask.CompletedTask;
        }

        if (!context.IsAnyEnabled(HttpLoggingFields.Request))
            return default;

        if (context.TryDisable(HttpLoggingFields.RequestHeaders))
            RedactRequestHeaders(context);

        return default;
    }

    public ValueTask OnResponseAsync(HttpLoggingInterceptorContext context)
    {
        if (!context.IsAnyEnabled(HttpLoggingFields.Response))
            return default;

        if (context.TryDisable(HttpLoggingFields.ResponseHeaders))
            RedactResponseHeaders(context);

        return default;
    }

    private static void RedactRequestHeaders(HttpLoggingInterceptorContext ctx)
    {
        foreach (var header in ctx.HttpContext.Request.Headers)
            ctx.AddParameter(header.Key, "[REDACTED]");
    }

    private static void RedactResponseHeaders(HttpLoggingInterceptorContext ctx)
    {
        foreach (var header in ctx.HttpContext.Response.Headers)
            ctx.AddParameter(header.Key, "[REDACTED]");
    }
}

// Registration
builder.Services.AddSingleton<IHttpLoggingInterceptor, SensitiveDataRedactionInterceptor>();
```

## Per-endpoint Control

```csharp
// Disable completely (health, metrics endpoints)
app.MapGet("/health", () => Results.Ok())
   .DisableHttpLogging();

// Custom fields per endpoint
app.MapPost("/api/orders", (OrderRequest req) => Results.Created())
   .WithHttpLogging(logging =>
   {
       logging.LoggingFields =
           HttpLoggingFields.RequestBody | HttpLoggingFields.ResponseStatusCode;
   });
```

## Outbound: DelegatingHandler for HttpClient

Use when you need to log calls made via `HttpClient` to external or internal services.

```csharp
public sealed class HttpLoggingHandler : DelegatingHandler
{
    private readonly ILogger _logger;

    public HttpLoggingHandler(ILogger logger) => _logger = logger;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = $"{request.RequestUri?.Host}{request.RequestUri?.AbsolutePath}";
        var safeHeaders = request.Headers.ExceptSensitiveHeaders();

        _logger.LogDebug(
            "HTTP {Method} {Url} — Headers: {Headers}",
            request.Method, url,
            string.Join(", ", safeHeaders.Select(h => $"[{h.Key}]")));

        var sw = Stopwatch.StartNew();
        var response = await base.SendAsync(request, cancellationToken);
        sw.Stop();

        _logger.LogDebug(
            "HTTP {Method} {Url} → {StatusCode} in {ElapsedMs}ms",
            request.Method, url, (int)response.StatusCode, sw.ElapsedMilliseconds);

        return response;
    }
}

// Header redaction helper
internal static class HttpHeaderExtensions
{
    private static readonly HashSet<string> SensitiveHeaders =
        new(StringComparer.OrdinalIgnoreCase) { "Authorization", "X-Api-Key", "Cookie" };

    public static IEnumerable<KeyValuePair<string, IEnumerable<string>>>
        ExceptSensitiveHeaders(this HttpRequestHeaders headers) =>
        headers.Where(h => !SensitiveHeaders.Contains(h.Key));
}

// Registration — per named/typed client
builder.Services
    .AddHttpClient<IExternalServiceClient, ExternalServiceClient>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["ExternalService:BaseUrl"]!);
    })
    .AddHttpMessageHandler(sp =>
    {
        var logger = sp.GetRequiredService<ILoggerFactory>()
            .CreateLogger("ExternalService");
        return new HttpLoggingHandler(logger);
    });
```

### With Refit / Polly

```csharp
builder.Services.AddTransient<HttpLoggingHandler>();

builder.Services
    .AddRefitClient<IExternalApi>()
    .ConfigureHttpClient(c => c.BaseAddress = new Uri("https://api.example.com"))
    .AddHttpMessageHandler<HttpLoggingHandler>();
```

## Rules

```
✅ Log only whitelisted headers — never log Authorization, Cookie, or secret tokens
✅ Use IHttpLoggingInterceptor for per-endpoint PII control (not global overrides)
✅ Enable body logging in development only; size-limit it in staging
✅ DelegatingHandler logs outbound HttpClient calls (inbound middleware won't capture them)
✅ Disable HttpLogging on health, liveness, and metrics endpoints
❌ Never log request/response bodies in production without PII redaction + explicit justification
❌ Never log passwords, tokens, or personally identifiable data
```
