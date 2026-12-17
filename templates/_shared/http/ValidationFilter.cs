using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ResultsNamespace;

namespace HttpNamespace;

/// <summary>Runs the validator of <typeparamref name="TRequest"/> before the endpoint.</summary>
public sealed class ValidationFilter<TRequest> : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        // ASP.NET Core runs the filters even when it could not read the request. It has already set the 400,
        // and the arguments may be missing.
        if (context.HttpContext.Response.StatusCode == StatusCodes.Status400BadRequest)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        TRequest request = context.Arguments.OfType<TRequest>().Single();
        IValidator<TRequest> validator = context.HttpContext.RequestServices.GetRequiredService<IValidator<TRequest>>();

        ValidationResult validation = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);
        if (validation.IsValid)
        {
            return await next(context);
        }

        Error[] errors = [.. validation.Errors
            .Select(f => new Error(f.ErrorCode, f.ErrorMessage, ErrorType.Validation, f.PropertyName))];

        return new ValidationError(errors).ToProblem();
    }
}

public static class ValidationFilterExtensions
{
    public static RouteHandlerBuilder WithValidation<TRequest>(this RouteHandlerBuilder builder) =>
        builder
            .AddEndpointFilter<ValidationFilter<TRequest>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}
