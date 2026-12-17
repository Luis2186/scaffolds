using Asp.Versioning;
using Asp.Versioning.Builder;
using HttpNamespace;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Serilog;

namespace App.Template.Api.Hosting;

/// <summary>Cross-cutting API setup: logging, errors, versioning, OpenAPI and health checks.</summary>
internal static class HostingExtensions
{
    public static void AddApiDefaults(this WebApplicationBuilder builder)
    {
        builder.Services.AddSerilog(logger => logger
            .ReadFrom.Configuration(builder.Configuration)
            .Enrich.FromLogContext()
            .WriteTo.Console(formatProvider: System.Globalization.CultureInfo.InvariantCulture));

        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ConcurrencyExceptionHandler>();
        builder.Services.AddApiVersioning();
        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();
        builder.Services.AddSingleton(TimeProvider.System);
    }

    public static void UseApiDefaults(this WebApplication app)
    {
        app.UseSerilogRequestLogging();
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
}
