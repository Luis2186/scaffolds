// Template: Complete Program.cs wireup for {RootNamespace}.Host.
// Replace TODOs with actual module Add{Module}Module / Add{Module}Presentation calls as modules ship.
//
// Replace placeholders:
//   {RootNamespace} → e.g. MyApp
//   {Module1}, {Module2}, ... → actual module names, e.g. Sales, Catalog
//
// ENDPOINT STYLE — two supported paths, choose one per project:
//   Controllers  (this template): uses AddControllers() / app.MapControllers() / Asp.Versioning.Mvc
//   Minimal APIs:                 uses AddApiVersioning() alone / app.NewVersionedApi() / Asp.Versioning.Http
//   For Minimal API wireup see: references/host-config.md §Wireup order — Minimal APIs
//   and references/endpoint-patterns-minimal.md
//
// Order matters. Do not reorder without understanding each block.

using System.Diagnostics;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using {RootNamespace}.Host.Infrastructure.ExceptionHandling;
// Add module usings here, one pair per module:
// using {RootNamespace}.Modules.{Module1}.Infrastructure;
// using {RootNamespace}.Modules.{Module1}.Presentation;
using {RootNamespace}.SharedKernel.Authorization;
using Scalar.AspNetCore;
using Serilog;

const string CorsPolicy = "Default";

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// 1. Serilog — replace default logger before anything else.
// ---------------------------------------------------------------------------

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "{RootNamespace}"));

// ---------------------------------------------------------------------------
// 2. Cross-cutting services
// ---------------------------------------------------------------------------

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicy, policy => policy
        .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
        .WithMethods("GET", "POST", "PUT", "DELETE", "PATCH")
        .WithHeaders("Authorization", "Content-Type", "Idempotency-Key", "X-Request-Id")
        .WithExposedHeaders("api-supported-versions", "api-deprecated-versions", "X-Request-Id")
        .AllowCredentials());
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Authentication:Authority"];
        options.Audience = builder.Configuration["Authentication:Audience"];
        options.TokenValidationParameters.ValidateIssuer = true;
        options.TokenValidationParameters.ValidateAudience = true;
        options.TokenValidationParameters.ValidateLifetime = true;
    });

builder.Services.AddAuthorization(options =>
{
    // Adapt these to the project's role / claim model.
    options.AddPolicy(Policies.Admin, policy =>
        policy.RequireAuthenticatedUser().RequireRole("Admin"));

    options.AddPolicy(Policies.Reader, policy =>
        policy.RequireAuthenticatedUser().RequireRole("Reader", "Admin"));

    options.AddPolicy(Policies.ServiceAccount, policy =>
        policy.RequireClaim("kind", "service_account"));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("per-user", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddFixedWindowLimiter("per-ip", config =>
    {
        config.Window = TimeSpan.FromMinutes(1);
        config.PermitLimit = 60;
        config.QueueLimit = 0;
    });
});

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

builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddExceptionHandler<DbUpdateExceptionHandler>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "{RootNamespace}";
        document.Info.Version = "v1";
        document.Info.Description = "Short description of what this API exposes.";
        return Task.CompletedTask;
    });
});

builder.Services
    .AddHealthChecks()
    .AddCheck("self", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy());
    // Each module typically registers its own AddDbContextCheck<{Module}DbContext> in
    // Add{Module}Infrastructure(...) — keep this top-level check minimal.

// ---------------------------------------------------------------------------
// 3. MVC + module Presentations
// ---------------------------------------------------------------------------

builder.Services
    .AddControllers(options =>
    {
        options.SuppressAsyncSuffixInActionNames = false;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressModelStateInvalidFilter = true;
    });
    // One Add{Module}Presentation() per module, e.g.:
    // .Add{Module1}Presentation()
    // .Add{Module2}Presentation();

// ---------------------------------------------------------------------------
// 4. API versioning (after AddControllers)
// ---------------------------------------------------------------------------

builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion = new ApiVersion(1.0);
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions = true;
        options.ApiVersionReader = new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";
        options.SubstituteApiVersionInUrl = true;
    });

// ---------------------------------------------------------------------------
// 5. Mediator (source-generated; scans referenced assemblies)
// ---------------------------------------------------------------------------

builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
});

// ---------------------------------------------------------------------------
// 6. Module facades (Application + Infrastructure)
// ---------------------------------------------------------------------------

// One Add{Module}Module(builder.Configuration) per module, e.g.:
// builder.Services
//     .Add{Module1}Module(builder.Configuration)
//     .Add{Module2}Module(builder.Configuration);

var app = builder.Build();

// ---------------------------------------------------------------------------
// Middleware order — DO NOT reorder.
// ---------------------------------------------------------------------------

app.UseSerilogRequestLogging();

app.UseExceptionHandler();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Cache-Control"] = "no-store";
    context.Response.Headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
    await next();
});

app.UseHttpsRedirection();
app.UseCors(CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

app.MapOpenApi("/openapi/{documentName}.json");

if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    app.MapScalarApiReference(options =>
    {
        options.Title = "{RootNamespace}";
        options.Theme = ScalarTheme.BluePlanet;
        options.AddDocument("v1");
    });
}

// Health check endpoints MUST have .RequireAuthorization() — exposing them without auth
// leaks infrastructure topology (db names, service names, etc.). See health-checks.md §What NOT to do.
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
}).RequireAuthorization();

app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).RequireAuthorization();

// Full report (all checks with details) — internal use only, restrict to admin role.
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var json = System.Text.Json.JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new { name = e.Key, status = e.Value.Status.ToString(), e.Value.Description })
        });
        await context.Response.WriteAsync(json);
    }
}).RequireAuthorization();

app.Run();
