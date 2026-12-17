# Aggregates and Entities

Aggregates are the unit of consistency in the Domain. Inside an aggregate, all rules are guaranteed to hold; across aggregates, eventual consistency is the rule. This page covers `AggregateRoot<TId>`, `Entity<TId>`, strongly-typed IDs, and behavior methods.

## Base classes (live in `SharedKernel`)

```csharp
// SharedKernel/Domain/Entity.cs
public abstract class Entity<TId> where TId : struct, IEquatable<TId>
{
    public TId Id { get; protected set; }

    protected Entity() { }
    protected Entity(TId id) => Id = id;

    public override bool Equals(object? obj) =>
        obj is Entity<TId> other && Id.Equals(other.Id) && GetType() == other.GetType();

    public override int GetHashCode() => HashCode.Combine(Id, GetType());
}
```

```csharp
// SharedKernel/Domain/AggregateRoot.cs
public abstract class AggregateRoot<TId> : Entity<TId> where TId : struct, IEquatable<TId>
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected AggregateRoot() { }
    protected AggregateRoot(TId id) : base(id) { }

    protected void RaiseEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}
```

Only `AggregateRoot<TId>` carries domain events. `Entity<TId>` is used for entities that live INSIDE an aggregate (they cannot raise events independently — the root coordinates).

## Strongly-typed IDs

```csharp
// Domain/Orders/OrderId.cs
namespace MyApp.Modules.Sales.Domain.Orders;

public readonly record struct OrderId(Guid Value)
{
    public static OrderId New() => new(Guid.CreateVersion7());
    // Guid.CreateVersion7(DateTimeOffset timestamp) accepts a TimeProvider-sourced timestamp for deterministic tests.
    public static OrderId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
```

Why `readonly record struct`:
- Value semantics — equality by `Value`, free `GetHashCode`, no boxing.
- Zero allocation when passed by value.
- EF Core maps cleanly via `HasConversion(id => id.Value, v => OrderId.From(v))` (column type is provider-specific — see your EF provider skill).

Why client-side generation:
- The factory method calls `OrderId.New()` BEFORE the insert; the ID is part of the in-memory aggregate from the start.
- Domain events that carry the ID work without a round-trip to the DB.
- EF maps with `.ValueGeneratedNever()`.

## Aggregate root pattern

```csharp
// Domain/Orders/Order.cs
namespace MyApp.Modules.Sales.Domain.Orders;

public sealed class Order : AggregateRoot<OrderId>
{
    // EF Core needs a parameterless constructor for materialization.
    // It is private — application code cannot reach it.
    private Order() { }

    private Order(
        OrderId id,
        CustomerId customerId,
        string reference,
        string? notes,
        DateTimeOffset createdAt) : base(id)
    {
        CustomerId = customerId;
        Reference = reference;
        Notes = notes;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public CustomerId CustomerId { get; private set; }
    public string Reference { get; private set; } = string.Empty;
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private readonly List<OrderLine> _lines = [];
    public IReadOnlyCollection<OrderLine> Lines => _lines.AsReadOnly();

    public static Order Create(
        CustomerId customerId,
        string reference,
        string? notes,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        if (reference.Length > 200)
            throw new ArgumentOutOfRangeException(nameof(reference), "Reference exceeds 200 characters.");

        var order = new Order(OrderId.New(), customerId, reference.Trim(), notes?.Trim(), now);
        order.RaiseEvent(new OrderCreated(order.Id, order.CustomerId, now));
        return order;
    }

    public void UpdateReference(string newReference, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newReference);
        if (newReference.Length > 200)
            throw new ArgumentOutOfRangeException(nameof(newReference), "Reference exceeds 200 characters.");

        var trimmed = newReference.Trim();
        if (Reference == trimmed) return;

        Reference = trimmed;
        UpdatedAt = now;
        RaiseEvent(new OrderReferenceChanged(Id, trimmed, now));
    }

    public void UpdateNotes(string? newNotes, DateTimeOffset now)
    {
        Notes = newNotes?.Trim();
        UpdatedAt = now;
    }
}
```

Key points:
- Two constructors: one parameterless (for EF) and one full (for the factory). Both `private`.
- All setters `private`. Mutation happens only via behavior methods (`UpdateReference`, `UpdateNotes`).
- Every method that produces a state transition accepts `DateTimeOffset now` — the entity NEVER reads the clock.
- Argument exceptions for invariant violations (programmer errors). Returning `Result.Failure(...)` reserved for EXPECTED domain failures (e.g. reference already taken — checked in the handler, not the entity).
- Domain events are raised inside the method that produced the change.

## Entity inside an aggregate (not the root)

When an aggregate contains other entities (relatively rare in simple modules), they extend `Entity<TId>`:

```csharp
// Hypothetical: an Order contains OrderLines as inner entities
public sealed class OrderLine : Entity<OrderLineId>
{
    private OrderLine() { }

    private OrderLine(
        OrderLineId id,
        ProductId productId,
        int quantity,
        DateTimeOffset addedAt) : base(id)
    {
        ProductId = productId;
        Quantity = quantity;
        AddedAt = addedAt;
    }

    public ProductId ProductId { get; private set; }
    public int Quantity { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }

    // Internal: only the Order aggregate root creates lines
    internal static OrderLine Create(ProductId productId, int quantity, DateTimeOffset now) =>
        new(OrderLineId.New(), productId, quantity, now);

    internal void UpdateQuantity(int newQuantity) => Quantity = newQuantity;
}
```

Visibility is `internal` for the factory and behavior methods — only the `Order` aggregate root reaches them. External callers ALWAYS go through the root.

## Reading the clock

The entity NEVER calls `DateTimeOffset.UtcNow`. The handler gets the current time from `TimeProvider`:

```csharp
internal sealed class CreateOrderCommandHandler(
    AppDbContext db,
    TimeProvider timeProvider) : ICommandHandler<CreateOrderCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var order = Order.Create(
            CustomerId.From(command.CustomerId),
            command.Reference,
            command.Notes,
            now);

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        return order.Id.Value;
    }
}
```

`TimeProvider` is .NET 8+'s built-in abstraction. Registered ONCE at the Host:

```csharp
// Program.cs
builder.Services.AddSingleton(TimeProvider.System);
```

Tests use `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`:

```csharp
var fakeTime = new FakeTimeProvider(DateTimeOffset.Parse("2026-05-29T10:00:00Z"));
var handler = new CreateOrderCommandHandler(db, fakeTime);
```

## Aggregate boundaries — keep them tight

Inside the aggregate:
- All rules are enforced atomically inside `SaveChangesAsync`.
- All entities share the same transaction.

Across aggregates:
- No direct references. Hold the other aggregate's ID, not the object.
- Coordinate via domain events + integration events (eventually consistent).

For most modules, every aggregate is single-root. Internal entities are rare; introduce them ONLY when the aggregate genuinely requires a child-with-identity (e.g. line items that grow attributes over time).

## Equality

Inherited from `Entity<TId>.Equals`: two entities are equal IF they have the same `Id` AND the same runtime type. This means:
- `order1 == order2` if both reference the same persistent order (same ID).
- `order1.Equals(customer1)` is FALSE even with identical underlying `Guid` — types differ.

Strongly-typed IDs solve the cross-type collision problem at the type level too: `OrderId.From(g) != CustomerId.From(g)` is a COMPILE error, not a runtime mismatch.
