using Asp.Versioning;
using Asp.Versioning.Builder;
using HttpNamespace;
using System.Security.Claims;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Scalar.AspNetCore;
using Serilog;

namespace App.Template.Api.Hosting;

/// <summary>Cross-cutting API setup: logging, errors, versioning, OpenAPI and health checks.</summary>
internal static class HostingExtensions
{
    public static void AddApiDefaults(this WebApplicationBuilder builder)
    {
        builder.Services.AddSerilog((services, logger) => logger
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .WriteTo.Console(formatProvider: System.Globalization.CultureInfo.InvariantCulture),
            // Each host owns its logger. With the static logger, stopping one host, such as a second one in a test, silences every other.
            preserveStaticLogger: true);

        // Every problem response goes through this service: those of the endpoints (ToProblem), of the exception
        // handlers and of a typed union such as Results<Ok, ProblemHttpResult>. So this one place puts its code on the log line.
        builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
            AddErrorCodeToLogLine(context.HttpContext, context.ProblemDetails));
        builder.Services.AddExceptionHandler<ConcurrencyExceptionHandler>();
        builder.Services.AddApiVersioning();
        builder.Services.AddApiDocument();
        builder.Services.AddHealthChecks();
        builder.Services.AddSingleton(TimeProvider.System);
    }

    public static void UseApiDefaults(this WebApplication app)
    {
        // The canonical log line: one event per request, with the fields of docs/conventions.md.
        app.UseSerilogRequestLogging(options =>
        {
            // The logger of this host: without it the line goes to the static logger, which is not configured.
            options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
            options.EnrichDiagnosticContext = (line, http) =>
            {
                // The route template groups requests: /items/{id:guid}, not /items/42.
                line.Set("Endpoint", (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched");
                line.Set("UserId", http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous");
            };
        });
        // In Development a request that cannot be read, such as malformed JSON, throws: it is still a 4xx.
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            StatusCodeSelector = exception =>
                (exception as BadHttpRequestException)?.StatusCode ?? StatusCodes.Status500InternalServerError,
        });
        app.UseStatusCodePages();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        // Live: the process answers. Ready: its dependencies answer too.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready");

        ApiVersionSet versions = app.NewApiVersionSet()
            .HasApiVersion(new ApiVersion(1, 0))
            .ReportApiVersions()
            .Build();

        app.MapGroup("api/v{version:apiVersion}")
            .WithApiVersionSet(versions)
            .MapApiEndpoints();
    }

    /// <summary>Puts the code of a refused request on its canonical log line.</summary>
    private static void AddErrorCodeToLogLine(HttpContext http, ProblemDetails problem)
    {
        if (problem.Extensions.TryGetValue("code", out object? code))
        {
            http.RequestServices.GetRequiredService<IDiagnosticContext>().Set("ErrorCode", code);
        }
    }
}
