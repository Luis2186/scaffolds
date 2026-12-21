---
name: vsa-cqrs
description: "Trigger: CQRS, Command, Query, Handler, Mediator, ISender, Result, pipeline behavior. Mediator (martinothamar) v3 + Result<T> + pipeline behaviors for Vertical Slice Architecture."
license: MIT
metadata:
  author: scaffolds
  version: "1.0"
---

## Activation Contract

- Creating a new Command, Query, or Handler inside a module's Application layer.
- Adding a new pipeline behavior (validation, logging, audit, transaction).
- Setting up Mediator in a new module or in the Host.
- Defining or using `Result<T>` / `Error` from SharedKernel.
- Mapping a Handler's `Result` into an HTTP response (cross-references [vsa-api](../vsa-api/SKILL.md)).

## Hard Rules

- Use `Mediator` by martinothamar v3 (source-generated dispatcher). NEVER MediatR (commercial since July 2025).
- Commands and Queries are `sealed record`s implementing the marker interface (`ICommand`, `ICommand<TResult>`, `IQuery<TResponse>`). Inputs are immutable.
- Handlers are `internal sealed class`. Never `public`. Never inject a Handler directly — go through `ISender`.
- One Handler per Command/Query. NEVER one class with multiple `Handle` methods for different messages.
- Handlers return `ValueTask<Result<T>>`. NEVER `Task<Result<T>>` — martinothamar/Mediator v3 handler interfaces are `ValueTask`-based. NEVER throw exceptions for expected business failures.
- Use `Result<T>` from SharedKernel. Implicit conversion `T → Result<T>.Success(T)` and `Error → Result<T>.Failure(Error)` is mandatory — use it, do not write `Result.Success(...)` by hand.
- Errors are `static class XErrors` per aggregate, returning `Error` instances with code pattern `{Module}.{Aggregate}.{Reason}`. The code is part of the public API contract; renaming is a breaking change.
- Inject `Mediator.ISender` (from `using Mediator;`) in controllers, endpoints, and handlers. `AddMediator()` registers it automatically — no custom adapter needed. Use `IMediator` only when you also need `IPublisher` in the same class. See [mediator-setup](references/mediator-setup.md#isender-vs-imediator).
- Pipeline behaviors implement `IPipelineBehavior<TMessage, TResponse>`. Register them ONCE in the Host using array ASSIGNMENT (`options.PipelineBehaviors = [typeof(A<,>), typeof(B<,>)]`) — NOT `.Add()`. Order matters — first in array = outermost.
- A Handler that fails MUST return `Result.Failure(error)`. A Handler that throws (e.g. `DbUpdateException`) is treated as an UNEXPECTED failure and surfaces through `IExceptionHandler` as 500.
- The source generator requires `dotnet build` to regenerate after a Handler is added. If `ISender.Send(...)` fails at runtime with "no handler", rebuild.

## Decision Gates

| Need | Action |
|---|---|
| New write feature | `XCommand` + `XCommandHandler` + `XCommandValidator` in `Application/{Aggregate}/{Feature}/`. |
| New read feature | `XQuery` + `XQueryHandler` + `XResponse` + `XMappingExtensions` in `Application/{Aggregate}/{Feature}/`. |
| Cross-cutting (validation, logging, audit) | New `IPipelineBehavior<,>` in Host (or SharedKernel if reusable). Registered in `Program.cs`. |
| Handler needs to call another Handler | Prefer **domain event + integration event**. Use `ISender` inside a Handler ONLY when truly atomic. |
| New error case | Add a method to `XErrors` in `Domain/{Aggregate}/Errors/`. Code is `{Module}.{Aggregate}.{Reason}`. |
| Validation rule | `AbstractValidator<XCommand>` (from FluentValidation) in the slice. ValidationBehavior picks it up automatically. See [dotnet-validation]. |
| Background work after the command | Domain event → integration event via outbox. See [vsa-architecture](../vsa-architecture/SKILL.md). |

## Execution Steps

1. Create the slice folder under `Application/{Aggregate}/{Feature}/`.
2. Write `XCommand.cs` or `XQuery.cs` as a `sealed record` implementing `ICommand<T>` / `IQuery<T>`.
3. Write `XCommandHandler.cs` (or `XQueryHandler.cs`) as `internal sealed class` with primary constructor injecting `DbContext` + `TimeProvider` + any module service. Implement `Handle(...)` returning `ValueTask<Result<T>>`.
4. For commands that mutate: validate FKs/uniqueness, call the Domain factory or behavior method, persist via `DbContext.SaveChangesAsync(ct)`, return the ID.
5. For queries: `AsNoTracking()`, project to Response DTO via `.Select(...)`, return `Result<TResponse>`. NotFound is a `Result.Failure(...)` — never throw.
6. If a validator is needed, add `XCommandValidator : AbstractValidator<XCommand>` in the same folder. The ValidationBehavior picks it up.
7. If a new cross-cutting concern is needed (rare), implement `IPipelineBehavior<TMessage, TResponse>` and register in the Host.

## Output Contract

- One `XCommand.cs` or `XQuery.cs` per feature.
- One `XCommandHandler.cs` or `XQueryHandler.cs`, `internal sealed`, single `Handle` method.
- (Optional) `XCommandValidator.cs` if input validation is needed.
- All return types are `Result<T>` or `Result`. No `throw` for expected failures.

## References

- [Commands and Queries](references/commands-and-queries.md)
- [Mediator setup (martinothamar v3)](references/mediator-setup.md)
- [The Result pattern](references/result-pattern.md)
- [Pipeline behaviors](references/pipeline-behaviors.md)
- [Anti-patterns](references/anti-patterns.md)
