# Pipeline Behaviors

A pipeline behavior is a middleware for `ISender.Send(...)` (which delegates to martinothamar's `IMediator` under the hood). It wraps the Handler invocation, gets to see the message and the response, and can short-circuit. Use one for every concern that is **cross-cutting across many Commands/Queries**.

## The interface

```csharp
// From Mediator.Abstractions
public interface IPipelineBehavior<TMessage, TResponse>
    where TMessage : IMessage
{
    ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken);
}
```

You implement it as an **open generic** (`MyBehavior<TMessage, TResponse>`). Mediator closes it per Command/Query at dispatch.

## Where to put behaviors

- Pure cross-cutting that every module reuses: `{RootNamespace}.SharedKernel.Application.Behaviors/`.
- Module-specific cross-cutting (rare): `{RootNamespace}.Modules.{Module}.Application/Behaviors/`.

In this project, ValidationBehavior and LoggingBehavior live in SharedKernel.

## Registration

```csharp
// In Program.cs
builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;

    // Order: first in the array = outermost.
    // Use array ASSIGNMENT — canonical API per martinothamar/Mediator README.
    options.PipelineBehaviors = [
        typeof(LoggingBehavior<,>),
        typeof(ValidationBehavior<,>),
    ];
});
```

## Recommended order

```
┌─ LoggingBehavior              ← sees everything, including validation failures
│   ┌─ AuditBehavior (optional) ← records the intent before validation
│   │   ┌─ ValidationBehavior   ← short-circuits if input is invalid
│   │   │   ┌─ TransactionBehavior (optional)
│   │   │   │   └─ Handler.Handle(...)
│   │   │   └─
│   │   └─
│   └─
└─
```

Rationale:
- **Logging first** — you want logs for invalid commands too.
- **Audit before validation** — if a command was issued (even invalid), it's evidence.
- **Validation early** — no point doing expensive work if input is bad.
- **Transaction innermost** — only opens for commands that pass validation.

## ValidationBehavior (the canonical example)

Full template in [assets/ValidationBehavior.template.cs](../assets/ValidationBehavior.template.cs). The idea:

```csharp
internal sealed class ValidationBehavior<TMessage, TResponse>(
    IEnumerable<IValidator<TMessage>> validators)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IMessage
    where TResponse : IResult
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken ct)
    {
        if (!validators.Any())
            return await next(message, ct);

        var context = new ValidationContext<TMessage>(message);

        var failures = (await Task.WhenAll(
                validators.Select(v => v.ValidateAsync(context, ct))))
            .SelectMany(r => r.Errors)
            .Where(e => e is not null)
            .Select(e => new Error(e.ErrorCode, e.ErrorMessage, ErrorType.Validation))
            .ToList();

        if (failures.Count == 0)
            return await next(message, ct);

        // Short-circuit: build a failed TResponse via reflection (no new() constraint needed).
        return CreateFailureResult(new ValidationError(failures));
    }
}
```

Key points:
- It accepts `IEnumerable<IValidator<TMessage>>` — if NO validators exist for the message type, the dependency injection gives an empty collection and we skip. No overhead for unvalidated messages.
- It runs ALL validators (rare to have more than one) and aggregates errors.
- On failure it builds a `Result.Failure(ValidationError(...))` of the response type. The Handler is never called.

The `CreateFailureResult` helper uses a small reflection trick to construct `Result<TValue>` of the right closed type. It does NOT require a `new()` constraint because it invokes `Result<T>.Failure(error)` via reflection. The cost is one type lookup per Command type, cached. See the template for the full implementation.

## LoggingBehavior

```csharp
internal sealed class LoggingBehavior<TMessage, TResponse>(
    IDiagnosticContext diagnosticContext)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IMessage
    where TResponse : IResult
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken ct)
    {
        diagnosticContext.Set("Command", typeof(TMessage).Name);

        var result = await next(message, ct);

        if (result.IsFailure)
            diagnosticContext.Set("ErrorCode", result.Error.Code);

        return result;
    }
}
```

Notes:
- Adds fields to the request's canonical log line instead of writing lines of its own: one event per request (see `dotnet-logging`, Canonical Log Line).
- `IDiagnosticContext` comes from Serilog and collects only inside `UseSerilogRequestLogging`: outside a request, `Set` records nothing. The job or consumer that sends the message puts the returned `Result` on its own canonical line, so a failure is never lost.
- The level of the line follows the rule in `dotnet-logging` (references/canonical-log-line.md): a refused request is found by `StatusCode` and `ErrorCode`, not by level.
- Exceptions reach the request line at `Error` level through the global handler.
- **Don't log the message payload** — it may contain PII or secrets. Log the type name.

## AuditBehavior (when audit log returns)

Currently postponed (engram 2479). When introduced, the design is:

1. Open a scoped `IAuditContext` with `(actorId, action, reason)`.
2. After the Handler returns (success or failure), append an `AuditLogEntry` row.
3. Run BEFORE `TransactionBehavior` so the audit row is part of the same transaction.

The behavior interface lets you do this with ~30 lines of code.

## TransactionBehavior (optional)

Useful when a Command does multiple `SaveChangesAsync` calls (rare in VSA — most Handlers do one). Don't add by default. When a slice legitimately needs multi-statement atomicity:

```csharp
internal sealed class TransactionBehavior<TMessage, TResponse>(
    SalesDbContext db)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : ICommand<TResponse>      // only commands, not queries
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken ct)
    {
        // Already inside one, for example when an inbox runs this command: whoever opened it decides.
        if (db.Database.CurrentTransaction is not null)
            return await next(message, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var response = await next(message, ct);

        if (response is IResult { IsSuccess: true })
            await tx.CommitAsync(ct);
        else
            await tx.RollbackAsync(ct);

        return response;
    }
}
```

Two caveats:
1. The DbContext is module-scoped. This behavior assumes ONE module's transaction. Cross-module atomicity needs the outbox, not a transaction.
2. Restricting to `ICommand<TResponse>` keeps it off Queries (where it's pointless).

## Don't write a behavior for one Handler

If a concern applies to ONE Handler, put it in that Handler. Behaviors pay off when they apply to many.

Rule of thumb: if the same `if` would appear at the top of 3+ Handlers, that's a behavior candidate.

## Behaviors and the source generator

Behaviors are also discovered by the source generator. After adding a new behavior:
- Register it in `AddMediator(...)`.
- Rebuild the solution.

If the behavior doesn't seem to run, check that you registered it BEFORE `builder.Build()`.

## Testing behaviors

Two options:
1. **Unit test the behavior in isolation**: instantiate it with mocked dependencies, mock `next`, assert it short-circuits or forwards.
2. **Integration test via `WebApplicationFactory`**: send a real HTTP request, observe the behavior of the full pipeline. Slower but catches DI registration mistakes.

Both have value. Default to integration tests for the full request path; add unit tests for non-trivial behavior logic (the validation aggregation, the audit context setup).
