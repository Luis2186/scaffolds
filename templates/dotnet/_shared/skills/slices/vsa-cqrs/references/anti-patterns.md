# Anti-Patterns

Things that look reasonable but break the model. Each entry includes the WHY because rules without reasons rot.

## Commands and Queries

### ❌ Public Handlers

```csharp
public class CreateOrderCommandHandler : ICommandHandler<...>
```

Handlers are an implementation detail of the slice. `public` invites direct injection from other modules, defeating the boundary. Always `internal sealed`.

### ❌ Injecting a Handler directly

```csharp
public class SomeService(CreateOrderCommandHandler handler) { ... }
```

The Handler is meant to be reached via Mediator. Direct injection couples the consumer to the concrete class AND skips the pipeline behaviors (no validation, no logging). Always go through `ISender.Send(...)`.

### ❌ One class implementing many Handlers

```csharp
internal sealed class OrderHandlers
    : ICommandHandler<CreateOrderCommand, Guid>,
      ICommandHandler<UpdateOrderCommand, Guid>,
      IQueryHandler<GetOrderQuery, OrderResponse>
{
    public ValueTask<Result<Guid>> Handle(CreateOrderCommand cmd, CancellationToken ct) { ... }
    public ValueTask<Result<Guid>> Handle(UpdateOrderCommand cmd, CancellationToken ct) { ... }
    public ValueTask<Result<OrderResponse>> Handle(GetOrderQuery q, CancellationToken ct) { ... }
}
```

This is "Service in disguise" — the very thing VSA replaces. One Handler per Command/Query, one file. If three slices share helpers, the helpers go in a Domain Service or a static helper, NOT in a shared Handler.

### ❌ Mutating the Command inside the Handler

Commands are `sealed record`s — immutable. If you find yourself wanting to mutate, that's a smell. Build a new value or pass derived data into the next step.

### ❌ Commands and Queries returning entities

```csharp
public sealed record GetOrderQuery(Guid Id) : IQuery<Order>;   // ← Domain entity
```

Leaks the Domain model. Renaming a Domain property silently breaks the API. Always return a Response DTO defined inside the slice.

### ❌ DTOs reused for Request and Response

Two DTOs always. `CreateOrderRequest` (what comes in) and `OrderResponse` (what goes out). Reusing one tells the client it can SET fields it can't.

## Result and Errors

### ❌ Throwing exceptions for expected failures

```csharp
if (!exists)
    throw new CustomerNotFoundException(customerId);
```

`Result.Failure(CustomerErrors.NotFound(...))` is the convention. Exceptions are reserved for the genuinely unexpected (DB down, programmer error). The cost is performance + a signature that lies about what can fail.

### ❌ Result without an Error type

```csharp
public sealed class Result<T>
{
    public T Value { get; }
    public string ErrorMessage { get; }   // ← stringly typed
}
```

The Error needs a `Code` (stable, machine-readable), a `Description` (human, can change), and a `Type` (drives HTTP status). String alone forces the consumer to parse messages.

### ❌ `Result<Order>` instead of `Result<OrderResponse>`

Same as "returning entities" — leaks Domain to the wire. Project to DTO inside the Handler.

### ❌ Catching exceptions in the Handler to return Result.Failure

```csharp
try
{
    db.Orders.Add(order);
    await db.SaveChangesAsync(ct);
    return order.Id.Value;
}
catch (DbUpdateException ex)
{
    return OrderErrors.SaveFailed(ex.Message);   // ❌
}
```

`DbUpdateException` is genuinely exceptional. The right place to translate it to HTTP is `DbUpdateExceptionHandler` (see [vsa-api/references/host-config](../../vsa-api/references/host-config.md)). The Handler shouldn't know about EF infrastructure failures.

The ONLY exception: if you have a SPECIFIC, EXPECTED DB error (e.g. unique constraint on a column you can't pre-check race-free), AND you map it to a domain error, AND you document why. Otherwise, let it bubble.

### ❌ `Result.Failure` without a code

```csharp
return new Result<Guid>(Error.None);   // ← Error.None code is empty string
```

`Error.None` is for representing "success without error". Real failures always have a non-empty code. The Code is part of the API contract.

## Mediator and pipeline

### ❌ Injecting `IMediator` everywhere

`IMediator` exposes `Publish(...)` (notifications). Use `ISender` (only `Send(...)`) for the 99% case. Reserve `IMediator` for explicit publishing from outside a Handler — rare and worth a comment.

### ❌ Sync-over-async with `.Result` or `.Wait()`

```csharp
var result = sender.Send(command).Result;   // ❌ deadlock waiting to happen
```

`ISender.Send` returns `ValueTask<T>`. Always `await`.

### ❌ Pipeline behaviors that do business logic

```csharp
internal sealed class OrderConfirmationBehavior<...> : IPipelineBehavior<...>
{
    public async ValueTask<TResponse> Handle(...)
    {
        // ❌ Behaviors are for CROSS-CUTTING concerns
        if (typeof(TMessage) == typeof(CreateOrderCommand)) { ... }
    }
}
```

If the behavior cares which Command it is, it's not cross-cutting — it's a Handler in disguise. Put the logic in the Command's Handler or in a Domain Service.

### ❌ Pipeline behaviors registered AFTER validation that need to see invalid commands

If you want to LOG invalid commands, the LoggingBehavior MUST be registered BEFORE ValidationBehavior — order in the `PipelineBehaviors` array assignment is outermost-first.

### ❌ Multiple Handlers for the same Command

The source generator picks ONE. Symptom: your changes don't apply. Architecture tests catch this; see [mediator-setup](mediator-setup.md).

### ❌ Notifications instead of integration events for cross-module reactions

`IPublisher.Publish(notification)` invokes handlers IN-PROCESS, synchronously (or via configured async). It's fine WITHIN a module. For CROSS-module reactions, use an integration event via the outbox — otherwise:
- A bug in Module B's handler can roll back Module A's transaction.
- Module A's tests load Module B's handlers.
- Boundaries leak.

See [vsa-architecture/references/cross-module-communication](../../vsa-architecture/references/cross-module-communication.md).

### ❌ Chains of `sender.Send(...)` inside a Handler

```csharp
public async ValueTask<Result<Guid>> Handle(CreateOrderCommand cmd, CancellationToken ct)
{
    var orderResult = await CreateOrderInternal(cmd, ct);
    if (orderResult.IsFailure) return orderResult.Error;

    await sender.Send(new SendConfirmationEmailCommand(orderResult.Value), ct);  // ❌
    await sender.Send(new RecordAuditLogCommand(...), ct);                       // ❌
    return orderResult.Value;
}
```

Each `sender.Send` runs the full pipeline (validation, logging, behaviors) — expensive AND it couples the Handler to other Handlers' existence. Use:
- Domain event published by the aggregate, handled by an in-module notification handler.
- Or an outbox row + integration event consumed by another module.

## Handler discipline

### ❌ Handlers with side effects after `SaveChangesAsync` that can fail

```csharp
db.Orders.Add(order);
await db.SaveChangesAsync(ct);

await emailService.SendConfirmationAsync(order.Id, ct);   // ❌ if this throws, DB is committed but email is not sent

return order.Id.Value;
```

Use the outbox pattern: write `OutboxMessage` alongside the order in the same `SaveChangesAsync` call. A dispatcher reads outbox rows and triggers the email. Failure is retried, not lost.

### ❌ Handlers that load entities and don't use them

```csharp
var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == cmd.CustomerId, ct);
if (customer is null) return CustomerErrors.NotFound(cmd.CustomerId);

// rest of the handler doesn't use `customer`
```

Use `AnyAsync(...)` if you only need to check existence. Cheaper query, no tracked entity to dirty the change tracker.

### ❌ Handlers using `_dbContext.SaveChangesAsync()` without `await`

`SaveChangesAsync` returns a `Task<int>`. If you don't await, the persistence races your `return order.Id.Value`. The HTTP 201 may go out before the row is committed. Always `await`.

### ❌ Handlers using `DateTime.UtcNow` directly

```csharp
var order = Order.Create(customerId, reference, notes, DateTime.UtcNow);   // ❌
```

Use `TimeProvider` (.NET 8+). Inject it. Pass `timeProvider.GetUtcNow()` to the domain. This makes tests deterministic with `FakeTimeProvider`.

## SharedKernel hygiene

### ❌ Putting business logic in SharedKernel

SharedKernel is for primitives (`Result`, `Error`, marker interfaces, `Entity` base, `ValueObject` base). It does NOT know about Orders, Customers, Products. If a helper depends on a module's Domain, it doesn't belong in SharedKernel.

### ❌ Adding `ICommand<T>` overloads with extra constraints

```csharp
public interface ITenantCommand<T> : ICommand<T>
{
    Guid TenantId { get; }
}
```

If multi-tenancy is a real concern, model it via a pipeline behavior that reads `TenantId` from `HttpContext` or claims. Don't proliferate marker interfaces.

## Architecture tests catch these

Each entry above can be enforced via NetArchTest:
- `internal` Handlers: `Types.Implementing(typeof(ICommandHandler<,>)).Should().NotBePublic()`.
- No exceptions for business failures: `Types.Implementing(typeof(ICommandHandler<,>)).Should().NotHaveDependencyOnAny("System.Exception subclasses")` — softer rule, audit manually.
- One Handler per Command: see the test in [mediator-setup](mediator-setup.md).

When the architecture skill is built, these rules are codified there. Until then, code review is the gate.
