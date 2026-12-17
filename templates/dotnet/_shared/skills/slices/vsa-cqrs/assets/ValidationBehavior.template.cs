// Template: ValidationBehavior — runs FluentValidation validators in the Mediator pipeline.
// Drop into: src/{RootNamespace}.SharedKernel/Application/Behaviors/
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//
// Registration (in Host Program.cs) — use array ASSIGNMENT, not .Add():
//   builder.Services.AddMediator(options =>
//   {
//       options.ServiceLifetime = ServiceLifetime.Scoped;
//       options.PipelineBehaviors = [
//           typeof(LoggingBehavior<,>),
//           typeof(ValidationBehavior<,>),
//       ];
//   });

using FluentValidation;
using Mediator;
using {RootNamespace}.SharedKernel.Application.Result;

namespace {RootNamespace}.SharedKernel.Application.Behaviors;

internal sealed class ValidationBehavior<TMessage, TResponse>(
    IEnumerable<IValidator<TMessage>> validators)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IMessage
    where TResponse : IResult
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        // No validators registered for this message type → skip.
        if (!validators.Any())
            return await next(message, cancellationToken);

        var context = new ValidationContext<TMessage>(message);

        var failures = (await Task.WhenAll(
                validators.Select(v => v.ValidateAsync(context, cancellationToken))))
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .Select(f => new Error(
                f.ErrorCode ?? "Validation.Failure",
                f.ErrorMessage,
                ErrorType.Validation))
            .ToList();

        if (failures.Count == 0)
            return await next(message, cancellationToken);

        // Short-circuit: build a failed TResponse and return it.
        return CreateFailureResult(new ValidationError(failures));
    }

    /// <summary>
    /// Constructs a failed <see cref="Result"/> or <see cref="Result{T}"/> of the right
    /// closed type to match TResponse. Uses one reflection call cached per type.
    /// </summary>
    private static TResponse CreateFailureResult(Error error)
    {
        var responseType = typeof(TResponse);

        if (responseType == typeof(Result.Result))
        {
            object boxed = Result.Result.Failure(error);
            return (TResponse)boxed;
        }

        // Result<T> — call Result<T>.Failure(error) via reflection.
        var failureMethod = responseType.GetMethod(
            nameof(Result<object>.Failure),
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            ?? throw new InvalidOperationException(
                $"Type {responseType.Name} does not expose a static Failure(Error) method.");

        var result = failureMethod.Invoke(null, new object[] { error })
            ?? throw new InvalidOperationException(
                $"Failure(Error) returned null for {responseType.Name}.");

        return (TResponse)result;
    }
}
