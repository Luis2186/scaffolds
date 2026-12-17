# Domain Events

A domain event records that something HAS HAPPENED inside an aggregate. It is past-tense (`OrderCreated`, `CustomerDeactivated`, `OrderConfirmed`) and immutable. Events are raised from inside the aggregate's behavior method, accumulated on the aggregate root, and dispatched when the transaction commits.

## The `IDomainEvent` interface

```csharp
// SharedKernel/Domain/IDomainEvent.cs
namespace MyApp.SharedKernel.Domain;

public interface IDomainEvent
{
    Guid Id { get; }
    DateTimeOffset OccurredOn { get; }
}
```

Minimal contract. Every event carries its own identity and the timestamp at which it occurred.

## Concrete events

Each module defines its events as `sealed record` types co-located with the aggregate that raises them:

```csharp
// Domain/Orders/Events/OrderCreated.cs
namespace MyApp.Modules.Sales.Domain.Orders.Events;

public sealed record OrderCreated(
    OrderId OrderId,
    CustomerId CustomerId,
    DateTimeOffset OccurredOn,
    Guid Id = default) : IDomainEvent
{
    public Guid Id { get; } = Id == default ? Guid.NewGuid() : Id;
}

public sealed record OrderConfirmed(
    OrderId OrderId,
    DateTimeOffset OccurredOn,
    Guid Id = default) : IDomainEvent
{
    public Guid Id { get; } = Id == default ? Guid.NewGuid() : Id;
}

public sealed record OrderCancelled(
    OrderId OrderId,
    string Reason,
    DateTimeOffset OccurredOn,
    Guid Id = default) : IDomainEvent
{
    public Guid Id { get; } = Id == default ? Guid.NewGuid() : Id;
}
```

Pattern:
- `sealed record` — equality, immutability, primary constructor for free.
- Past tense verb in the name (`Created`, `Confirmed`, `Cancelled`). NEVER imperative (`CreateOrder` is a Command, NOT an event).
- Carry the minimum data downstream handlers need. Do NOT carry the whole entity.
- `Id` defaults to `Guid.NewGuid()` so callers don't have to pass it; useful when reconstituting from an audit table you DO want to preserve.

## Raising events from the entity

The aggregate root is the ONLY place that creates events:

```csharp
public sealed class Order : AggregateRoot<OrderId>
{
    public static Order Create(CustomerId customerId, string reference, string? notes, DateTimeOffset now)
    {
        // ... validation
        var order = new Order(OrderId.New(), customerId, reference, notes, now);
        order.RaiseEvent(new OrderCreated(order.Id, order.CustomerId, now));
        return order;
    }

    public Result Confirm(DateTimeOffset now)
    {
        // ... validation, mutation
        RaiseEvent(new OrderConfirmed(Id, now));
        return Result.Success();
    }
}
```

`RaiseEvent` is `protected` on `AggregateRoot<TId>` and appends to the internal list. The list is exposed read-only as `DomainEvents`.

## Dispatching events

Events are dispatched BEFORE the save, in the same transaction and with the same `DbContext`. The standard approach is an EF `SaveChangesInterceptor` — registered as scoped in each module's Infrastructure DI.

```csharp
// SharedKernel/Infrastructure/DomainEventDispatchInterceptor.cs
public sealed class DomainEventDispatchInterceptor(IServiceProvider serviceProvider) : SaveChangesInterceptor
{
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken ct = default)
    {
        if (eventData.Context is null) return result;

        // Resolved here, not in the constructor: the handlers need the DbContext that is being created.
        var publisher = serviceProvider.GetRequiredService<IPublisher>();

        // A handler can change another aggregate and raise more events, so repeat until there are none.
        while (true)
        {
            var aggregates = eventData.Context.ChangeTracker
                .Entries<IHasDomainEvents>()
                .Where(e => e.Entity.DomainEvents.Count > 0)
                .Select(e => e.Entity)
                .ToList();

            if (aggregates.Count == 0) return result;

            var domainEvents = aggregates.SelectMany(a => a.DomainEvents).ToList();
            aggregates.ForEach(a => a.ClearDomainEvents());

            foreach (var domainEvent in domainEvents)
            {
                await publisher.Publish(domainEvent, ct);
            }
        }
    }

    // The synchronous save would skip the events without any sign of it.
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
        => throw new NotSupportedException("Use SaveChangesAsync.");
}

// SharedKernel/Domain/IHasDomainEvents.cs
public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }
    void ClearDomainEvents();
}
```

`AggregateRoot<TId>` implements `IHasDomainEvents` implicitly via its members.

`IPublisher` is from `Mediator` (martinothamar). It dispatches the event to ALL handlers that implement `INotificationHandler<TEvent>`.

Why before: what a handler adds to the `DbContext` (a projection, an outbox row) is saved together with the aggregate. Dispatching after the commit loses the event if the app stops in between.

## Domain event handler (Application layer)

```csharp
// Application/Orders/Events/OrderCreatedHandler.cs
namespace MyApp.Modules.Sales.Application.Orders.Events;

internal sealed class OrderCreatedHandler(
    ILogger<OrderCreatedHandler> logger) : INotificationHandler<OrderCreated>
{
    public ValueTask Handle(OrderCreated notification, CancellationToken ct)
    {
        logger.LogInformation(
            "Order {OrderId} created for customer {CustomerId} at {OccurredOn}.",
            notification.OrderId.Value,
            notification.CustomerId.Value,
            notification.OccurredOn);

        return ValueTask.CompletedTask;
    }
}
```

Conventions:
- Handler lives in `Application/{Aggregate}/Events/`.
- `internal sealed class` — invisible to other modules.
- It changes the same `DbContext` and NEVER calls `SaveChangesAsync`: the save that is running includes its changes.
- No external effects (email, HTTP): the save can still fail and they cannot be undone. Add an integration event to the outbox and do them in its handler.
- Cross-module side effects go through an integration event, NOT a domain event handler.

## Cross-module: don't reach across with domain events

Domain events are INTERNAL to the module. They MUST NOT be consumed by other modules directly.

If module B needs to react to "something happened in module A":

1. Module A's domain event handler ADDS an integration event to the Outbox, saved in the same transaction.
2. A dispatcher picks the integration event up and routes it via the message broker (or in-process bus during the monolith phase).
3. Module B implements an integration event handler.

See your architecture skill (e.g. `vsa-architecture/references/cross-module-communication.md`) for the outbox pattern. The line is:

- **Domain event**: in-module. In the same transaction, via Mediator notification. Carries the aggregate's internal IDs.
- **Integration event**: cross-module. Async via outbox. Carries the public contract from the module's `PublicContracts` project.

## Duplicates

Domain event handlers run once per save and their changes commit with it, so they do not need to check for duplicates. Integration event handlers do, because the outbox delivers at least once: see the inbox in `dotnet-messaging`.

## Failure modes

- **Handler throws**: the exception leaves `SaveChangesAsync` and NOTHING is saved, the aggregate included. If the reaction may fail without undoing the change, it belongs in an integration event handler.
- **The save fails or the transaction rolls back**: what the handlers added is discarded with it. Correct.

## What NOT to do

- ❌ Raise events from a Command Handler. Events belong to the aggregate's behavior methods.
- ❌ Carry the full entity in the event payload. Carry IDs and the minimum delta.
- ❌ Use a domain event as a cross-module trigger. Use an integration event.
- ❌ Mutate the aggregate from a domain event handler. Handlers REACT; they do not modify the source.
- ❌ Forget to `ClearDomainEvents()` after dispatch. The interceptor does it; if you dispatch manually (rare), do it yourself.
- ❌ Add side effects in the event payload (e.g. open HTTP connections inside the record). The record is data only.
