// Template: Global IExceptionHandler implementations.
// Drop into: src/{RootNamespace}.Host/Infrastructure/ExceptionHandling/
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//
// Register in Program.cs (order matters — specific BEFORE generic):
//   builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
//   builder.Services.AddExceptionHandler<DbUpdateExceptionHandler>();
//   builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
//   builder.Services.AddProblemDetails();
//   app.UseExceptionHandler();

using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace {RootNamespace}.Host.Infrastructure.ExceptionHandling;

// =====================================================================================
// Generic fallback — catches everything not handled by a specific handler above it.
// =====================================================================================

internal sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError(
            exception,
            "Unhandled exception while processing {Method} {Path}: {Message}",
            httpContext.Request.Method,
            httpContext.Request.Path,
            exception.Message);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Internal Server Error",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.6.1",
                Instance = $"{httpContext.Request.Method} {httpContext.Request.Path}",
                Extensions =
                {
                    ["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier
                }
            },
            Exception = exception
        });
    }
}

// =====================================================================================
// Specific — FluentValidation thrown outside the Mediator pipeline (defensive).
// =====================================================================================

internal sealed class ValidationExceptionHandler(
    ILogger<ValidationExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not ValidationException validation)
            return false;

        logger.LogWarning(
            validation,
            "Validation failed for {Method} {Path}",
            httpContext.Request.Method,
            httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        var errors = validation.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ErrorMessage).ToArray());

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                Detail = "One or more validation errors occurred.",
                Instance = $"{httpContext.Request.Method} {httpContext.Request.Path}",
                Extensions =
                {
                    ["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier,
                    ["errors"] = errors
                }
            },
            Exception = exception
        });
    }
}

// =====================================================================================
// Specific — EF Core concurrency / unique constraint violations.
// =====================================================================================

internal sealed class DbUpdateExceptionHandler(
    ILogger<DbUpdateExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateException dbUpdateException)
            return false;

        var (statusCode, title, detail) = dbUpdateException switch
        {
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Conflict",
                "The resource was modified by another request. Reload and try again."),
            _ when IsUniqueConstraintViolation(dbUpdateException) => (
                StatusCodes.Status409Conflict,
                "Conflict",
                "A resource with the same unique key already exists."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                "An unexpected database error occurred.")
        };

        logger.LogError(
            dbUpdateException,
            "DbUpdateException while processing {Method} {Path}: {Message}",
            httpContext.Request.Method,
            httpContext.Request.Path,
            dbUpdateException.Message);

        httpContext.Response.StatusCode = statusCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = $"{httpContext.Request.Method} {httpContext.Request.Path}",
                Extensions =
                {
                    ["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier
                }
            },
            Exception = exception
        });
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        // Provider-specific markers — extend per the database used by the project.
        //   Oracle:     ORA-00001
        //   PostgreSQL: 23505
        //   SQL Server: 2627 / 2601
        var inner = exception.InnerException?.Message ?? string.Empty;
        return inner.Contains("ORA-00001", StringComparison.OrdinalIgnoreCase)
            || inner.Contains("23505", StringComparison.OrdinalIgnoreCase)
            || inner.Contains("2627", StringComparison.OrdinalIgnoreCase)
            || inner.Contains("2601", StringComparison.OrdinalIgnoreCase);
    }
}
