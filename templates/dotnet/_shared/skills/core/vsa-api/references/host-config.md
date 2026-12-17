# Cross-Cutting Host Configuration

Everything that lives in `{RootNamespace}.Host/Program.cs` is documented here. The Host is small — it wires modules, applies cross-cutting middleware, and starts the app. Business logic NEVER lives here.

## Global Problem Details

`AddProblemDetails` enables ASP.NET Core's default behavior of producing Problem Details for unhandled status codes (404, 405, 415, 500). The `CustomizeProblemDetails` callback runs for every Problem Details response — both the ones built by `error.ToProblem(...)` and the ones built by the framework.

```csharp
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
        ctx.ProblemDetails.Extensions["instance"] =
            $"{ctx.HttpContext.Request.Method} {ctx.HttpContext.Request.Path}";
    };
});
```

Even auto-generated 404s now carry `traceId` and `instance`. Support staff can correlate ANY error to a structured log entry.

## Global IExceptionHandler

`IExceptionHandler` (introduced in .NET 8) replaces the old **lambda/path overload** of `UseExceptionHandler` — i.e., `app.UseExceptionHandler("/error")` or `app.UseExceptionHandler(app => { ... })`. You still call `app.UseExceptionHandler()` (the **no-argument overload**) in the middleware pipeline; that call activates the DI-registered handler(s). What changes is that the handler logic now lives in a class implementing `IExceptionHandler`, not inline in a lambda or at a redirect path.

Implementations live in `{RootNamespace}.Host/Infrastructure/ExceptionHandling/`.

```csharp
internal sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Unhandled exception: {Message}", exception.Message);

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title  = "Internal Server Error",
            Type   = "https://tools.ietf.org/html/rfc9110#section-15.6.1"
        };

        httpContext.Response.StatusCode = problemDetails.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext    = httpContext,
            ProblemDetails = problemDetails,
            Exception      = exception
        });
    }
}

// Registration
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
```

Multiple `IExceptionHandler`s can be chained — add specific handlers BEFORE the global one (e.g. `DbUpdateExceptionHandler` for EF Core conflicts that should map to 409).

## CORS

```csharp
const string CorsPolicy = "Default";

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicy, policy => policy
        .WithOrigins(
            builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
        .WithMethods("GET", "POST", "PUT", "DELETE", "PATCH")
        .WithHeaders("Authorization", "Content-Type", "Idempotency-Key", "X-Request-Id")
        .WithExposedHeaders(
            "api-supported-versions", "api-deprecated-versions", "X-Request-Id")
        .AllowCredentials());
});

// later
app.UseCors(CorsPolicy);
```

Allowed origins come from configuration. NEVER `AllowAnyOrigin()` — production APIs are consumed by specific, known frontends.

## Security headers

```csharp
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"]     = "nosniff";
    context.Response.Headers["X-Frame-Options"]            = "DENY";
    context.Response.Headers["Referrer-Policy"]            = "no-referrer";
    context.Response.Headers["Cache-Control"]              = "no-store";
    context.Response.Headers["Strict-Transport-Security"]  =
        "max-age=31536000; includeSubDomains";
    await next();
});
```

`Cache-Control: no-store` is the safe default for an API. Endpoints that opt into output caching override it. See [middleware](middleware.md) for the general middleware guide.

## Rate limiting

```csharp
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title  = "Too Many Requests",
            Type   = "https://tools.ietf.org/html/rfc6585#section-4"
        };
        await context.HttpContext.Response.WriteAsJsonAsync(problem, ct);
    };

    // Per-user policy for authenticated endpoints
    options.AddPolicy("per-user", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window      = TimeSpan.FromMinutes(1),
                QueueLimit  = 0
            }));

    // Per-IP policy for public endpoints
    options.AddFixedWindowLimiter("per-ip", config =>
    {
        config.Window      = TimeSpan.FromMinutes(1);
        config.PermitLimit = 60;
        config.QueueLimit  = 0;
    });
});

app.UseRateLimiter();
```

**Minimal APIs** opt in: `.RequireRateLimiting("per-user")` on the route builder.
**Controllers** opt in: `[EnableRateLimiting("per-user")]` on the action or controller.

## Authentication and authorization

```csharp
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Authentication:Authority"];
        options.Audience  = builder.Configuration["Authentication:Audience"];
        options.TokenValidationParameters.ValidateIssuer   = true;
        options.TokenValidationParameters.ValidateAudience = true;
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.Admin, policy =>
        policy.RequireAuthenticatedUser().RequireRole("Admin"));

    options.AddPolicy(Policies.Reader, policy =>
        policy.RequireAuthenticatedUser().RequireRole("Reader", "Admin"));

    options.AddPolicy(Policies.ServiceAccount, policy =>
        policy.RequireClaim("kind", "service_account"));
});
```

Policy names live in `{RootNamespace}.SharedKernel.Authorization.Policies` (a static class of constants).

## Wireup order — Minimal APIs

```csharp
var builder = WebApplication.CreateBuilder(args);

// 1. Serilog
builder.Host.UseSerilog((ctx, services, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .ReadFrom.Services(services));

// 2. Cross-cutting services
builder.Services.AddCors(...);
builder.Services.AddAuthentication(...).AddJwtBearer(...);
builder.Services.AddAuthorization(...);
builder.Services.AddRateLimiter(...);
builder.Services.AddProblemDetails(...);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi(...);
builder.Services.AddHealthChecks();

// 3. Module presentations (IApiEndpoint auto-registration)
builder.Services
    .AddSalesPresentation()      // RegisterApiEndpointsFromAssemblyContaining<SalesMarker>()
    .AddInventoryPresentation();

// 4. API versioning
builder.Services.AddApiVersioning(/* ... */);

// 5. Mediator (source-generated)
builder.Services.AddMediator();

// 6. Module facades (Application + Infrastructure)
builder.Services
    .AddSalesModule(builder.Configuration)
    .AddInventoryModule(builder.Configuration);

var app = builder.Build();

// Middleware order
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.Use(/* security headers */);
app.UseHttpsRedirection();
app.UseCors("Default");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Versioned route groups — endpoints register under their group
var v1 = app.NewVersionedApi()
             .MapGroup("/api/v{version:apiVersion}")
             .HasApiVersion(new ApiVersion(1, 0));

v1.MapApiEndpoints();   // calls MapEndpoint on every IApiEndpoint

app.MapOpenApi("/openapi/{documentName}.json");
app.MapScalarApiReference(/* ... */);
app.MapHealthChecks("/health/live", /* ... */);
app.MapHealthChecks("/health/ready", /* ... */);

app.Run();
```

## Wireup order — MVC Controllers

```csharp
var builder = WebApplication.CreateBuilder(args);

// 1. Serilog
builder.Host.UseSerilog((ctx, services, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .ReadFrom.Services(services));

// 2. Cross-cutting services (same as above)
builder.Services.AddCors(...);
builder.Services.AddAuthentication(...).AddJwtBearer(...);
builder.Services.AddAuthorization(...);
builder.Services.AddRateLimiter(...);
builder.Services.AddProblemDetails(...);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi(...);
builder.Services.AddHealthChecks();

// 3. MVC + module Presentations
builder.Services
    .AddControllers(options =>
    {
        options.SuppressAsyncSuffixInActionNames = false;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressModelStateInvalidFilter = true;  // validation in pipeline, not here
    })
    .AddSalesPresentation()       // PartManager picks up Sales controllers
    .AddInventoryPresentation();

// 4. API versioning (after AddControllers)
builder.Services
    .AddApiVersioning(/* ... */)
    .AddMvc()
    .AddApiExplorer(/* ... */);

// 5. Mediator
builder.Services.AddMediator();

// 6. Module facades
builder.Services
    .AddSalesModule(builder.Configuration)
    .AddInventoryModule(builder.Configuration);

var app = builder.Build();

// Middleware order (same as Minimal APIs)
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.Use(/* security headers */);
app.UseHttpsRedirection();
app.UseCors("Default");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapOpenApi("/openapi/{documentName}.json");
app.MapScalarApiReference(/* ... */);
app.MapHealthChecks("/health/live", /* ... */);
app.MapHealthChecks("/health/ready", /* ... */);

app.Run();
```

## Optional concerns (introduce when justified, NOT day 1)

### Idempotency keys

**Trigger**: clients retry POST/PUT/PATCH (timeouts, network glitches) AND duplicate execution would cause harm (double-charge, double-create).

Implementation is a Mediator pipeline behavior, NOT an endpoint/controller concern. It reads `Idempotency-Key` from the request, looks up `(key, command-hash)` in a store, and either replays the prior response or executes + stores + returns. TTL: 24h. The store lives in a shared infrastructure schema.

If the API only serves idempotent operations or duplicate execution is naturally harmless, do NOT add this.

### Output caching

**Trigger**: a GET endpoint returns data that changes much more slowly than its request rate, AND the freshness window is acceptable.

**Minimal APIs**: `.CacheOutput(policy => policy.Expire(TimeSpan.FromSeconds(N)).Tag("orders"))`.
**Controllers**: `[OutputCache(Duration = N, Tags = ["orders"])]`.

Cache invalidation by tag from the command handlers that mutate the underlying data. NEVER cache user-specific responses without a per-user partition key.

### Server-Sent Events / WebSockets

**Trigger**: a real-time UI feature requires push. These are NOT REST and break Problem Details semantics — design the endpoint and its error envelope separately.

## What NOT to do

- Don't register module-specific services in `Program.cs`. Use `Add{Module}Module(...)`.
- Don't add `app.UseEndpoints(...)` — top-level routing has been the standard since .NET 6.
- Don't catch exceptions in `Program.cs`. Let `IExceptionHandler` do it.
- Don't disable HSTS in production.
- Don't use `app.UseDeveloperExceptionPage()` in any environment. Problem Details + `IExceptionHandler` is the contract.
