using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ResultsNamespace;

namespace HttpNamespace;

/// <summary>The only place that turns an <see cref="Error"/> into an HTTP response.</summary>
public static class ResultExtensions
{
    // The return type keeps the type of the success, so the OpenAPI document describes what the endpoint really answers.
    public static Results<TSuccess, ProblemHttpResult> ToHttp<TSuccess>(this Result result, Func<TSuccess> onSuccess)
        where TSuccess : IResult =>
        result.IsSuccess ? onSuccess() : result.Error.ToProblem();

    public static Results<TSuccess, ProblemHttpResult> ToHttp<TValue, TSuccess>(this Result<TValue> result, Func<TValue, TSuccess> onSuccess)
        where TSuccess : IResult =>
        result.IsSuccess ? onSuccess(result.Value) : result.Error.ToProblem();

    /// <summary>The 400 for a request that ASP.NET Core could not read. It already described the failure, so there is no <see cref="Error"/>.</summary>
    public static ProblemHttpResult UnreadableRequest() => TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest);

    public static ProblemHttpResult ToProblem(this Error error)
    {
        Dictionary<string, object?> extensions = new() { ["code"] = error.Code };

        if (error is ValidationError validation)
        {
            extensions["errors"] = validation.Errors
                .Select(e => new { code = e.Code, description = e.Description, property = e.PropertyName })
                .ToArray();
        }

        return TypedResults.Problem(
            detail: error.Description,
            statusCode: error.Type switch
            {
                ErrorType.Validation => StatusCodes.Status400BadRequest,
                ErrorType.NotFound => StatusCodes.Status404NotFound,
                ErrorType.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status500InternalServerError,
            },
            extensions: extensions);
    }
}
