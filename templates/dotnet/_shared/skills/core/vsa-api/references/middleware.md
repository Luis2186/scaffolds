# Custom Middleware

Patterns for writing custom ASP.NET Core middleware. Style-neutral — applies to both Minimal API and Controller projects.

## Three ways to create middleware

| Approach | Lifetime | DI support | Recommended |
|---|---|---|---|
| Inline `app.Use(...)` delegate | N/A | Closure capture only | One-liners (e.g. security headers) |
| Convention-based class | Singleton (default) | Scoped via `InvokeAsync` params | Avoid — unsafe if you forget the rules |
| `IMiddleware` (factory-based) | You choose | Full constructor DI | **Preferred for all production middleware** |

## Preferred: IMiddleware (factory-based)

`IMiddleware` is the safest approach. The compiler enforces the correct signature; DI lifetime is explicit; scoped services are injected normally via the constructor.

```csharp
// {RootNamespace}.Host/Infrastructure/Middleware/ExecutionTimeMiddleware.cs
public sealed class ExecutionTimeMiddleware(
    ILogger<ExecutionTimeMiddleware> logger) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var sw = Stopwatch.StartNew();

        await next(context);

        sw.Stop();

        logger.LogDebug(
            "{Method} {Path} completed in {ElapsedMs}ms with {StatusCode}",
            context.Request.Method,
            context.Request.Path,
            sw.ElapsedMilliseconds,
            context.Response.StatusCode);
    }
}
```

Registration:

```csharp
// In Program.cs — DI registration BEFORE app.Build()
builder.Services.AddScoped<ExecutionTimeMiddleware>();

// Pipeline registration AFTER app.Build()
app.UseMiddleware<ExecutionTimeMiddleware>();
```

Because `IMiddleware` is factory-based, the framework calls `IMiddlewareFactory.Create(...)` per request, which creates the instance from the DI container with the configured lifetime. **Scoped services work with no special tricks.**

## Inline delegate (for simple, stateless concerns)

Use for one-liners that do not need DI and never warrant a dedicated class:

```csharp
// Security headers — lives in Program.cs
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"]        = "DENY";
    context.Response.Headers["Referrer-Policy"]        = "no-referrer";
    context.Response.Headers["Cache-Control"]          = "no-store";
    context.Response.Headers["Strict-Transport-Security"] =
        "max-age=31536000; includeSubDomains";
    await next(context);
});
```

Do NOT use inline delegates for anything that has DI dependencies — the closure capture model is fragile.

## Convention-based class (avoid)

The convention approach is shown here only so you can recognize and refactor it:

```csharp
// Avoid: developer must remember three rules or the middleware silently breaks
public class LoggingMiddleware
{
    private readonly RequestDelegate _next;

    public LoggingMiddleware(RequestDelegate next) => _next = next;

    // Scoped services injected as method parameters — not obvious, brittle
    public async Task InvokeAsync(HttpContext context, ILoggingService loggingService)
    {
        loggingService.LogRequest(context.Request.Method, context.Request.Path);
        await _next(context);
        loggingService.LogResponse(context.Response.StatusCode);
    }
}
```

Problems:
- Singleton lifetime by default — easy to capture a scoped service accidentally via the constructor.
- `InvokeAsync` method name and signature are magic strings; a typo compiles but the middleware never runs.
- DI for scoped services via method parameters is non-obvious and bypasses normal constructor injection.

Prefer `IMiddleware` in every case.

## Short-circuiting

To stop processing (return a response without calling the next middleware), write directly to `HttpContext.Response` and do NOT call `await next(context)`:

```csharp
public async Task InvokeAsync(HttpContext context, RequestDelegate next)
{
    if (!context.Request.Headers.ContainsKey("X-Required-Header"))
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status  = 400,
            Title   = "Missing required header",
            Type    = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
        });
        return;   // short-circuit — next middleware never runs
    }

    await next(context);
}
```

## Middleware ordering

Order in `Program.cs` is critical. The canonical order for cross-cutting middleware:

```csharp
// After app.Build():
app.UseSerilogRequestLogging();     // 1. Log every request/response
app.UseExceptionHandler();          // 2. Global unhandled exception → Problem Details
app.Use(/* security headers */);    // 3. Headers on every response
app.UseHttpsRedirection();          // 4. Redirect HTTP → HTTPS
app.UseCors("Default");             // 5. CORS preflight handling
app.UseAuthentication();            // 6. Resolve the ClaimsPrincipal
app.UseAuthorization();             // 7. Enforce policies
app.UseRateLimiter();               // 8. Rate limit AFTER auth (partition by user ID)
app.UseMiddleware<ExecutionTimeMiddleware>();  // 9. Custom concerns after framework middleware
// app.MapControllers() or app.MapApiEndpoints() come last
```

Rules:
- Exception handler MUST be early — it wraps all downstream middleware.
- Authentication MUST come before Authorization.
- Rate limiter AFTER authentication so you can partition by authenticated user.
- Custom middleware goes AFTER the framework middleware it depends on (e.g. after `UseAuthentication` if it reads the `ClaimsPrincipal`).

## Extension method (optional but cleaner)

Wrap `UseMiddleware<T>()` in an extension for discoverability:

```csharp
public static class MiddlewareExtensions
{
    public static IApplicationBuilder UseExecutionTime(
        this IApplicationBuilder app) =>
        app.UseMiddleware<ExecutionTimeMiddleware>();
}

// Usage in Program.cs
app.UseExecutionTime();
```

## What NOT to do

- Don't inject scoped services into convention-based middleware constructors — they will be captured at Singleton scope and share state across requests.
- Don't catch exceptions in middleware and swallow them — let them propagate to `IExceptionHandler`.
- Don't add `app.UseEndpoints(...)` — top-level route mapping (`MapControllers()`, `MapApiEndpoints()`) is the .NET 6+ pattern.
- Don't log the entire request body — it contains PII. Use structured logging with explicit safe fields.
- Don't put business logic in middleware — it belongs in Command/Query handlers.
