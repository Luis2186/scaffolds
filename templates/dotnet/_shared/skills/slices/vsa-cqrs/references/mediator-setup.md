# Mediator Setup (martinothamar v3)

We use [`Mediator` by Martin Othamar](https://github.com/martinothamar/Mediator) — NOT MediatR (commercial since July 2025). It is **source-generated** at build time. No reflection at runtime. Significantly faster than MediatR.

## NuGet packages

```xml
<PackageReference Include="Mediator.SourceGenerator" PrivateAssets="all" />
<PackageReference Include="Mediator.Abstractions" />
```

`Mediator.SourceGenerator` is build-time only (`PrivateAssets="all"`) — it does not ship in your output. `Mediator.Abstractions` ships and contains `IMessage`, `ICommand`, `IQuery`, `IRequest`, the handler interfaces, and `IPipelineBehavior<,>`.

Versions pinned in `Directory.Packages.props`. See [vsa-architecture/assets/Directory.Packages.props](../../vsa-architecture/assets/Directory.Packages.props).

## DI registration in the Host

```csharp
// Program.cs

builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
});
```

That single call is enough. The source generator scans **every referenced assembly** at build time, finds every `ICommand`, `IQuery`, and their `Handler`s, and emits the dispatcher code.

### Why `ServiceLifetime.Scoped`

- Handlers inject `DbContext` (which is Scoped).
- A Singleton Handler would capture a Scoped dependency — `InvalidOperationException` at startup.
- Transient creates a new Handler per `Send(...)`. Wasteful when Scoped already exists per HTTP request.
- Scoped is the sane default.

## Registering pipeline behaviors

```csharp
builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
    // Order matters — first in the array runs OUTERMOST.
    // Use array ASSIGNMENT (not .Add()) — this is the canonical API per martinothamar/Mediator README.
    options.PipelineBehaviors = [
        typeof(LoggingBehavior<,>),
        typeof(ValidationBehavior<,>),
    ];
});
```

The behaviors are open generics `IPipelineBehavior<TMessage, TResponse>`. The Mediator runtime closes them per Command/Query at dispatch.

**Recommended order** (outermost → innermost):

1. `LoggingBehavior` — sees everything, including failures from the validator.
2. `AuditBehavior` (optional, when introduced) — records the intent.
3. `ValidationBehavior` — short-circuits if input is invalid.
4. `TransactionBehavior` (optional) — opens a transaction for Commands.
5. Handler executes.

A behavior registered AFTER `ValidationBehavior` will NOT see invalid commands — the validator already returned. Position behaviors accordingly.

## How `ISender.Send(...)` resolves to the right Handler

At BUILD time, the source generator emits a `Mediator` class (in your assembly) with a giant `switch` on the runtime type of the message:

```csharp
// Generated code (simplified)
public ValueTask<TResponse> Send<TResponse>(IMessage<TResponse> message, CancellationToken ct)
{
    return message switch
    {
        CreateOrderCommand cmd => HandleCreateOrder(cmd, ct),
        GetOrderQuery q => HandleGetOrder(q, ct),
        // ... one entry per Command/Query in the solution
    };
}
```

No reflection. No dictionary lookup at runtime. The cost of `sender.Send(...)` is effectively a virtual call + a switch.

## Source generator gotchas

These bite everyone at least once.

### 1. New Handler doesn't dispatch

You added `CancelOrderCommandHandler` and at runtime `sender.Send(new CancelOrderCommand(...))` throws "no handler registered".

**Cause**: the source generator runs at build time. If your IDE didn't trigger a rebuild, the dispatcher is stale.

**Fix**: `dotnet build` (or rebuild in Rider/VS).

### 2. Handler in a different assembly is not picked up

**Cause**: the source generator scans assemblies referenced by the **assembly that calls `AddMediator(...)`**. If your Host references `Sales.Application` directly, fine. If it only references `Sales.Presentation` (which references `Sales.Application`), the chain works — but only because of transitive project references.

**Fix**: make sure the Host references every module's Infrastructure (which transitively pulls Application and Domain).

### 3. Multiple handlers for the same Command/Query

The source generator picks ONE and the runtime ignores the others — silently. Symptom: your "fix" doesn't apply.

**Fix**: enforce one Handler per Command via architecture test:

```csharp
// In ArchitectureTests
[Fact]
public void There_Is_One_Handler_Per_Command()
{
    var commands = typeof(MyApp.SharedKernel.AssemblyReference).Assembly
        .GetTypes()
        .Where(t => typeof(ICommand).IsAssignableFrom(t) && !t.IsAbstract);

    foreach (var command in commands)
    {
        var handlers = AllAssemblies()
            .SelectMany(a => a.GetTypes())
            .Where(t => t.GetInterfaces()
                .Any(i => i.IsGenericType
                       && i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
                       && i.GenericTypeArguments[0] == command));

        handlers.Count().Should().Be(1, $"command {command.Name} should have exactly one handler");
    }
}
```

### 4. The Handler's `Handle` method isn't found

The Handler MUST implement `ValueTask<TResponse> Handle(TMessage message, CancellationToken cancellationToken)`. NOT `Task<>`. NOT a different parameter name. The source generator matches on signature.

In SharedKernel we wrap martinothamar's interfaces (see [commands-and-queries](commands-and-queries.md)) so the signature is enforced by the wrapper interface — you can't get it wrong.

### 5. `record struct` Commands fail to dispatch

The source generator handles `record class` and `class`. `record struct` boxing through the `IMessage<TResponse>` interface works but is wasteful. Just use `sealed record` (which is `record class`).

## ISender vs IMediator

martinothamar/Mediator v3 exports `ISender` directly (`src/Mediator/ISender.cs`). The library's `IMediator` inherits both `ISender` and `IPublisher`:

```
IMediator : ISender, IPublisher
```

`AddMediator()` registers `ISender`, `IMediator`, and `IPublisher` in DI automatically — no custom adapter needed.

### Inject `Mediator.ISender` in controllers, endpoints, and handlers

```csharp
using Mediator;

// Constructor injection (controller)
public sealed class OrdersController(ISender sender) : ControllerBase { ... }

// Parameter injection (Minimal API)
private static async Task<IResult> Handle(
    [FromBody] CreateOrderRequest request,
    ISender sender,        // injected by the framework
    CancellationToken ct)
{
    Result<Guid> result = await sender.Send(request.ToCommand(), ct);

    return result.Match(
        onSuccess: id => TypedResults.Created($"/orders/{id}", new CreatedResource(id)),
        onFailure: e => e.ToProblem());
}
```

**Why `ISender` and not `IMediator`?**
- `ISender` is send-only — no `Publish`. Injecting it communicates that the caller dispatches commands/queries but does NOT fire notifications directly.
- `IMediator` extends `ISender` with `IPublisher`. Inject it only where you also need to publish (rare outside of integration-event coordinators).
- For publishing domain events from inside a Handler, inject `IPublisher` — not `ISender` or `IMediator`.

### How the return type resolves

The project's marker interfaces (see [commands-and-queries](commands-and-queries.md)) are:

```csharp
public interface ICommand<TResult> : Mediator.ICommand<Result<TResult>>;
public interface IQuery<TResponse> : Mediator.IQuery<Result<TResponse>>;
```

So `CreateOrderCommand : ICommand<Guid>` is, transitively, `Mediator.ICommand<Result<Guid>>`.

When you call `sender.Send(createOrderCommand, ct)`, the library's typed overload is:

```csharp
ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken ct = default);
```

The compiler infers `TResponse = Result<Guid>`, so the call returns `ValueTask<Result<Guid>>` — exactly what the endpoint expects. No adapter, no boxing, no wrapping.

### Registration — no extra line needed

```csharp
// Program.cs — AddMediator() registers ISender, IMediator, and IPublisher automatically.
builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.PipelineBehaviors = [
        typeof(LoggingBehavior<,>),
        typeof(ValidationBehavior<,>),
    ];
});
// Nothing else needed for ISender. Do NOT add a custom ISender registration.
```

**Hard Rule:** Inject `Mediator.ISender` (from `using Mediator;`) in controllers, endpoints, and handlers. Inject `Mediator.IPublisher` where you need to publish notifications. Do NOT create a custom ISender wrapper or adapter — the library provides it.

## Notifications (domain events)

```csharp
public sealed record OrderConfirmed(OrderId Id, DateTimeOffset At) : INotification;

internal sealed class AddOrderSummaryHandler(SalesDbContext db)
    : INotificationHandler<OrderConfirmed>
{
    public ValueTask Handle(OrderConfirmed notification, CancellationToken ct)
    {
        // Saved with the order: domain events are dispatched before the save.
        db.OrderSummaries.Add(new OrderSummary(notification.Id.Value, notification.At));
        return ValueTask.CompletedTask;
    }
}
```

`publisher.Publish(notification, ct)` invokes ALL registered handlers one after another (default). Do NOT configure the parallel publisher: the handlers share one `DbContext`, which is not thread-safe. Use for cross-cutting reactions WITHIN a module. For cross-module reactions and external effects such as emails, use **integration events via outbox**, not notifications — see [vsa-architecture/references/cross-module-communication](../../vsa-architecture/references/cross-module-communication.md).

## Troubleshooting checklist

- [ ] Build artifacts are fresh (`dotnet clean && dotnet build`).
- [ ] The Host references every module assembly that contains a Handler.
- [ ] `AddMediator(...)` is called BEFORE `app = builder.Build()`.
- [ ] `ServiceLifetime.Scoped` is set.
- [ ] No two Handlers implement the same `ICommandHandler<TCommand, TResult>`.
- [ ] The Handler's signature exactly matches `ValueTask<Result<T>> Handle(TCommand, CancellationToken)`.
- [ ] You're injecting `Mediator.ISender` (not `IMediator`) in controllers and endpoints — unless you also need `IPublisher`, in which case inject `IMediator`.

## When to inject `IMediator` instead of `ISender`

`ISender` covers all send (dispatch) operations. Inject `IMediator` only when you also need `IPublisher.Publish(...)` in the same class — for example, a coordinator that dispatches a command and then publishes a domain event. This is rare. In practice, publishing domain events belongs inside the Handler, not in controllers or endpoints.
