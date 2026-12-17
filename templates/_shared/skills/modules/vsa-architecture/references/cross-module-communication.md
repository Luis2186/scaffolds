# Cross-Module Communication

Modules MUST NOT reference each other's internals. When module A needs something from module B, choose one of two patterns based on whether the call is sync (request/response) or async (fire-and-forget).

## Decision: sync vs async

| Need | Pattern |
|---|---|
| Module A needs data from B right now to answer a request | **Module Public Contract** (sync, interface in `B.PublicContracts`) |
| Module A wants to notify B that something happened, B reacts later | **Integration Event** (async, via outbox) |
| Module A wants to read AND write to B's tables | Refused — B owns its data. A consumes events or contracts. |

When in doubt, default to **async / integration events**. Sync coupling is the harder coupling to undo later.

## Module Public Contract (sync)

Each module that exposes data to others adds a small public-contracts project. Example for a `Sales` module:

```
src/Modules/Sales/
├── {RootNamespace}.Modules.Sales.PublicContracts/   # ONLY interfaces + DTOs
│   ├── {RootNamespace}.Modules.Sales.PublicContracts.csproj
│   ├── ISalesQueries.cs
│   ├── Dto/
│   │   ├── OrderSummary.cs
│   │   └── CustomerSummary.cs
│   └── AssemblyReference.cs
├── {RootNamespace}.Modules.Sales.Domain/
├── {RootNamespace}.Modules.Sales.Application/
├── {RootNamespace}.Modules.Sales.Infrastructure/
└── {RootNamespace}.Modules.Sales.Presentation/
```

```csharp
// {RootNamespace}.Modules.Sales.PublicContracts/ISalesQueries.cs
namespace {RootNamespace}.Modules.Sales.PublicContracts;

public interface ISalesQueries
{
    Task<OrderSummary?> GetOrderSummaryAsync(Guid orderId, CancellationToken ct);
    Task<IReadOnlyList<OrderSummary>> GetOrdersForCustomerAsync(Guid customerId, CancellationToken ct);
}

public sealed record OrderSummary(Guid Id, Guid CustomerId, string Reference);
```

Implementation lives in `Sales.Application` (or `Sales.Infrastructure`) — internal to the module:

```csharp
// {RootNamespace}.Modules.Sales.Application/PublicQueries/SalesQueries.cs
namespace {RootNamespace}.Modules.Sales.Application.PublicQueries;

internal sealed class SalesQueries(SalesDbContext db) : ISalesQueries
{
    public async Task<OrderSummary?> GetOrderSummaryAsync(Guid orderId, CancellationToken ct)
    {
        return await db.Orders
            .Where(o => o.Id == OrderId.From(orderId))
            .Select(o => new OrderSummary(o.Id.Value, o.CustomerId.Value, o.Reference))
            .FirstOrDefaultAsync(ct);
    }
    // ...
}
```

Registered in the module's Application DI:

```csharp
services.AddScoped<ISalesQueries, SalesQueries>();
```

Consumer module (e.g. Shipping) references **only** `{RootNamespace}.Modules.Sales.PublicContracts.csproj`. It never sees `Sales.Domain`, `Sales.Application`, or `Sales.Infrastructure`.

```csharp
// {RootNamespace}.Modules.Shipping.Application/.../CreateShipmentHandler.cs
internal sealed class CreateShipmentHandler(
    ISalesQueries salesQueries,
    ShippingDbContext db) : ICommandHandler<CreateShipmentCommand, Guid>
{
    public async ValueTask<Result<Guid>> Handle(CreateShipmentCommand cmd, CancellationToken ct)
    {
        var order = await salesQueries.GetOrderSummaryAsync(cmd.OrderId, ct);
        if (order is null)
            return OrderErrors.NotFound(cmd.OrderId);

        // ... proceed
    }
}
```

## Integration Events (async)

When module A wants to notify, not query. Implemented via the **Outbox Pattern**:

1. The producer module's command handler appends an `OutboxMessage` to its DbContext in the same transaction as the business change.
2. A background dispatcher (Quartz or hosted service) reads unprocessed outbox rows and publishes them to the message broker (or directly to the in-process bus for the monolith phase).
3. Subscriber modules handle the integration event in their own `IIntegrationEventHandler<T>` implementations.

Integration events live in the producer's `PublicContracts` project so subscribers can reference them without depending on the producer's internals:

```csharp
// {RootNamespace}.Modules.Sales.PublicContracts/IntegrationEvents/OrderConfirmedIntegrationEvent.cs
namespace {RootNamespace}.Modules.Sales.PublicContracts.IntegrationEvents;

public sealed record OrderConfirmedIntegrationEvent(
    Guid OrderId,
    Guid CustomerId,
    string Reference,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
```

`IIntegrationEvent` is a marker in `{RootNamespace}.SharedKernel`.

## When to introduce PublicContracts

NOT day 1. Until the second module appears that genuinely needs cross-module data, the project does NOT need any `PublicContracts.csproj`. Premature creation produces empty projects.

Trigger to create the first `PublicContracts`:
- A real feature in module B requires data or notifications from module A.
- AND the call cannot be solved by reorganizing the data into the consuming module.

When that moment arrives, create the project, move the minimum necessary contract into it, and update the architecture tests to allow exactly that reference.

## Anti-patterns

- ❌ `Module.A.Application` directly referencing `Module.B.Application`.
- ❌ Cross-module data sharing via shared tables.
- ❌ Cross-module data sharing via shared DbContext.
- ❌ `PublicContracts` containing implementation, only interfaces and DTOs.
- ❌ Integration events containing internal types from the producer's Domain.
- ❌ Sync chains across 3+ modules to answer one request (re-design the boundaries instead).
