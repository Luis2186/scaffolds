# Commands and Queries

The two primitives of CQRS in this project. They look similar; they have different rules.

## The interfaces (in SharedKernel)

```csharp
// Command WITHOUT return value (rare — most return at least the ID)
public interface ICommand : Mediator.ICommand<Result.Result>;

// Command WITH return value
public interface ICommand<TResult> : Mediator.ICommand<Result<TResult>>;

// Query — always returns a value
public interface IQuery<TResponse> : Mediator.IQuery<Result<TResponse>>;

// Handlers
public interface ICommandHandler<TCommand>
    : Mediator.ICommandHandler<TCommand, Result.Result>
    where TCommand : ICommand;

public interface ICommandHandler<TCommand, TResult>
    : Mediator.ICommandHandler<TCommand, Result<TResult>>
    where TCommand : ICommand<TResult>;

public interface IQueryHandler<TQuery, TResponse>
    : Mediator.IQueryHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;
```

These thin wrappers exist so that Handlers always return `Result<T>` — the underlying martinothamar interfaces don't enforce that.

## When is it a Command vs a Query?

| Property | Command | Query |
|---|---|---|
| Mutates state | ✅ Yes | ❌ Never |
| Side effects (events, audit) | ✅ Possible | ❌ Never |
| Return value | ID of created resource, or void | Always returns data |
| EF tracking | Yes (entity is tracked, modified, saved) | `AsNoTracking()` always |
| Validation | Almost always | Rare (input is usually just IDs/filters) |
| Idempotency concern | Yes | N/A (queries are idempotent by nature) |

**Rule of thumb**: if you call `SaveChangesAsync`, it's a Command. If you only call `ToListAsync` / `FirstOrDefaultAsync`, it's a Query.

## Naming conventions

- Command: `{Verb}{Aggregate}Command`. Examples: `CreateOrderCommand`, `ConfirmOrderCommand`, `CancelOrderCommand`, `UpdateOrderNotesCommand`.
- Query: `{Verb}{Aggregate}Query`. Examples: `GetOrderQuery`, `ListOrdersQuery`, `SearchOrdersQuery`.
- Handler: same name + `Handler` suffix. `CreateOrderCommandHandler`.
- Response (Query output): `{Aggregate}Response`. `OrderResponse`. Suffix is `Response`, not `Dto`.

## Where they live

```
Application/{Aggregate}/{Feature}/
├── {Verb}{Aggregate}Command.cs                ← the input record
├── {Verb}{Aggregate}CommandHandler.cs         ← the logic
├── {Verb}{Aggregate}CommandValidator.cs       ← (if needed)
└── {Verb}{Aggregate}Request.cs                ← HTTP DTO (Presentation reads this)
```

For queries:

```
Application/{Aggregate}/{Feature}/
├── Get{Aggregate}Query.cs
├── Get{Aggregate}QueryHandler.cs
├── {Aggregate}Response.cs
└── {Aggregate}MappingExtensions.cs            ← Entity → Response, internal static
```

The mapping extension is INSIDE the slice that uses it. Never in a top-level `Mappers/` folder.

## Why `sealed record` for both

- **Immutability**: a Command is a snapshot of an intent at a moment. Handlers should not be mutating their input.
- **Value equality**: useful for tests (`expectedCommand.Should().Be(actualCommand)`).
- **Concise syntax**: `public sealed record CreateOrderCommand(Guid CustomerId, string Reference)` is one line.
- **`sealed`**: prevents inheritance. There is no good reason to subclass a Command.

## Why Handlers are `internal sealed`

- `internal` keeps them out of other modules' reach. They're called via Mediator, not by reference.
- `sealed` is a small JIT optimization and a signal that this class is not designed to be extended.
- `public` Handlers are an anti-pattern — they suggest the Handler is part of the module's contract, but the Command + Handler are an implementation detail of the slice.

## A complete Command + Handler

```csharp
// CreateOrderCommand.cs
public sealed record CreateOrderCommand(
    Guid CustomerId,
    string Reference,
    string? Notes) : ICommand<Guid>;

// CreateOrderCommandHandler.cs
internal sealed class CreateOrderCommandHandler(
    SalesDbContext db,
    TimeProvider timeProvider)
    : ICommandHandler<CreateOrderCommand, Guid>
{
    public async ValueTask<Result<Guid>> Handle(
        CreateOrderCommand command,
        CancellationToken ct)
    {
        var customerId = CustomerId.From(command.CustomerId);

        if (!await db.Customers.AnyAsync(c => c.Id == customerId, ct))
            return CustomerErrors.NotFound(command.CustomerId);

        if (await db.Orders.AnyAsync(o =>
                o.CustomerId == customerId &&
                o.Reference == command.Reference, ct))
            return OrderErrors.ReferenceAlreadyTaken(command.Reference);

        var order = Order.Create(
            customerId,
            command.Reference,
            command.Notes,
            timeProvider.GetUtcNow());

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        return order.Id.Value;
    }
}
```

Notice:
- `return CustomerErrors.NotFound(...)` — implicit conversion to `Result<Guid>.Failure(error)`.
- `return order.Id.Value` — implicit conversion to `Result<Guid>.Success(value)`.
- No `try/catch`. No `throw new ...Exception()` for expected failures.

## A complete Query + Handler

```csharp
// GetOrderQuery.cs
public sealed record GetOrderQuery(Guid Id) : IQuery<OrderResponse>;

// OrderResponse.cs
public sealed record OrderResponse(
    Guid Id,
    Guid CustomerId,
    string Reference,
    string? Notes,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

// GetOrderQueryHandler.cs
internal sealed class GetOrderQueryHandler(SalesDbContext db)
    : IQueryHandler<GetOrderQuery, OrderResponse>
{
    public async ValueTask<Result<OrderResponse>> Handle(
        GetOrderQuery query, CancellationToken ct)
    {
        var orderId = OrderId.From(query.Id);

        var response = await db.Orders
            .AsNoTracking()
            .Where(o => o.Id == orderId)
            .Select(o => new OrderResponse(
                o.Id.Value,
                o.CustomerId.Value,
                o.Reference,
                o.Notes,
                o.Status.ToString(),
                o.CreatedAt,
                o.UpdatedAt))
            .FirstOrDefaultAsync(ct);

        return response is null
            ? OrderErrors.NotFound(query.Id)
            : response;
    }
}
```

Notice:
- `AsNoTracking()` first thing.
- Projection inline in `.Select(...)` — no entity materialization, no over-fetching.
- `NotFound` is a `Result.Failure`, not an exception.

## CancellationToken: never optional

Every `Handle` method takes a `CancellationToken ct` and forwards it to every async call. Missing this is a build error (`CA2016`). Clients that abort should not waste DB work.
