// Template: Result → IActionResult / ProblemDetails extensions.
// Drop into: src/{RootNamespace}.SharedKernel/Application/Http/
//
// File 1: ResultActionExtensions.cs
// File 2: ErrorProblemDetailsExtensions.cs
//
// Both classes live in {RootNamespace}.SharedKernel because every module's Presentation needs them.
//
// Replace:
//   {RootNamespace} → e.g. MyApp

// =====================================================================================
// File 1 — ResultActionExtensions.cs
// =====================================================================================

using Microsoft.AspNetCore.Mvc;

namespace {RootNamespace}.SharedKernel.Application.Http;

public static class ResultActionExtensions
{
    public static IActionResult Match(
        this Result result,
        Func<IActionResult> onSuccess,
        Func<Error, IActionResult> onFailure)
        => result.IsSuccess ? onSuccess() : onFailure(result.Error);

    public static IActionResult Match<TValue>(
        this Result<TValue> result,
        Func<TValue, IActionResult> onSuccess,
        Func<Error, IActionResult> onFailure)
        => result.IsSuccess ? onSuccess(result.Value) : onFailure(result.Error);

    public static TResult Match<TValue, TResult>(
        this Result<TValue> result,
        Func<TValue, TResult> onSuccess,
        Func<Error, TResult> onFailure)
        => result.IsSuccess ? onSuccess(result.Value) : onFailure(result.Error);
}


// =====================================================================================
// File 2 — ErrorProblemDetailsExtensions.cs
// =====================================================================================

using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace {RootNamespace}.SharedKernel.Application.Http;

public static class ErrorProblemDetailsExtensions
{
    public static ObjectResult ToProblem(this Error error, HttpContext httpContext)
    {
        var statusCode = MapStatusCode(error.Type);

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = TitleFor(error.Type),
            Type = RfcLinkFor(error.Type),
            Detail = error.Description,
            Instance = $"{httpContext.Request.Method} {httpContext.Request.Path}"
        };

        problem.Extensions["code"] = error.Code;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        if (error is ValidationError validation)
        {
            problem.Extensions["errors"] = validation.Errors
                .Select(e => new ValidationErrorDto(e.Code, e.Description))
                .ToArray();
        }

        return new ObjectResult(problem)
        {
            StatusCode = statusCode,
            ContentTypes = { "application/problem+json" }
        };
    }

    private static int MapStatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation   => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden    => StatusCodes.Status403Forbidden,
        ErrorType.NotFound     => StatusCodes.Status404NotFound,
        ErrorType.Conflict     => StatusCodes.Status409Conflict,
        ErrorType.Problem      => StatusCodes.Status422UnprocessableEntity,
        ErrorType.RateLimited  => StatusCodes.Status429TooManyRequests,
        _                      => StatusCodes.Status500InternalServerError
    };

    private static string TitleFor(ErrorType type) => type switch
    {
        ErrorType.Validation   => "Bad Request",
        ErrorType.Unauthorized => "Unauthorized",
        ErrorType.Forbidden    => "Forbidden",
        ErrorType.NotFound     => "Not Found",
        ErrorType.Conflict     => "Conflict",
        ErrorType.Problem      => "Unprocessable Entity",
        ErrorType.RateLimited  => "Too Many Requests",
        _                      => "Internal Server Error"
    };

    private static string RfcLinkFor(ErrorType type) => type switch
    {
        ErrorType.Validation   => "https://tools.ietf.org/html/rfc9110#section-15.5.1",
        ErrorType.Unauthorized => "https://tools.ietf.org/html/rfc9110#section-15.5.2",
        ErrorType.Forbidden    => "https://tools.ietf.org/html/rfc9110#section-15.5.4",
        ErrorType.NotFound     => "https://tools.ietf.org/html/rfc9110#section-15.5.5",
        ErrorType.Conflict     => "https://tools.ietf.org/html/rfc9110#section-15.5.10",
        ErrorType.Problem      => "https://tools.ietf.org/html/rfc9110#section-15.5.21",
        ErrorType.RateLimited  => "https://tools.ietf.org/html/rfc6585#section-4",
        _                      => "https://tools.ietf.org/html/rfc9110#section-15.6.1"
    };

    private sealed record ValidationErrorDto(string Code, string Description);
}
