# Cross-Module Transactions

Two strategies for coordinating writes across modules. Default to eventual; use strong only when all-or-nothing is a hard business requirement.

---

## 1. Eventual Consistency via Domain / Integration Events

One module commits its local transaction and publishes a domain event. A domain event handler writes an integration event to the Outbox (same transaction). Other modules subscribe and execute their own local transactions asynchronously.

```csharp
internal sealed class CreateShipmentHandler(
    ShipmentsDbContext context,
    IStockModuleApi stockApi,
    IEventPublisher eventPublisher) : ICreateShipmentHandler
{
    public async ValueTask<Result<ShipmentResponse>> HandleAsync(
        CreateShipmentRequest request,
        CancellationToken cancellationToken)
    {
        // 1. Validate (read-only — call PublicApi, no cross-schema writes)
        var stockCheck = await stockApi.GetStockLevelAsync(
            request.ProductCode, cancellationToken);
        if (!stockCheck.IsSuccess || stockCheck.Quantity < request.Quantity)
            return ShipmentErrors.InsufficientStock(request.ProductCode);

        // 2. Persist local aggregate
        var shipment = new Shipment { /* ... */ };
        await context.Shipments.AddAsync(shipment, cancellationToken);

        // 3. Publish event — Outbox writes it in the same SaveChanges transaction
        await eventPublisher.PublishAsync(
            new ShipmentCreatedEvent(shipment.Id, shipment.OrderId, request.ProductCode, request.Quantity),
            cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        return shipment.MapToResponse();
    }
}
```

For Outbox mechanics (transactional write, processor, idempotent consumer / Inbox) see [dotnet-messaging](../../dotnet-messaging/SKILL.md).

**Advantages:** loose coupling, resilience, scalability, easy to add new consumers.  
**Challenges:** data is temporarily inconsistent; compensating transactions needed for partial failures; harder to trace.

---

## 2. Strong Consistency via TransactionManager

A `TransactionManager` holds a single `IDbContextTransaction` shared across all participating module DbContexts. All succeed or all roll back — ACID guarantees. Works ONLY when all schemas are in the SAME physical database.

### ITransactionManager / TransactionManager

```csharp
public interface ITransactionManager
{
    IDbContextTransaction? CurrentTransaction { get; }
    void SetTransaction(IDbContextTransaction transaction);
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
}

public class TransactionManager : ITransactionManager
{
    private IDbContextTransaction? _currentTransaction;

    public IDbContextTransaction? CurrentTransaction => _currentTransaction;

    public void SetTransaction(IDbContextTransaction transaction)
    {
        _currentTransaction = transaction;
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is null)
            throw new InvalidOperationException("No transaction in progress");

        try
        {
            await _currentTransaction.CommitAsync(cancellationToken);
        }
        finally
        {
            _currentTransaction.Dispose();
            _currentTransaction = null;
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is null) return;

        try
        {
            await _currentTransaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            _currentTransaction.Dispose();
            _currentTransaction = null;
        }
    }
}
```

Registration (scoped — one instance per HTTP request):

```csharp
builder.Services.AddScoped<ITransactionManager, TransactionManager>();
```

### DbContext Override

Each participating module's DbContext must join the shared transaction inside `SaveChangesAsync`:

```csharp
public class ShipmentsDbContext : DbContext
{
    private readonly ITransactionManager _transactionManager;

    public ShipmentsDbContext(
        DbContextOptions<ShipmentsDbContext> options,
        ITransactionManager transactionManager) : base(options)
    {
        _transactionManager = transactionManager;
    }

    public DbSet<Shipment> Shipments { get; set; }
    public DbSet<ShipmentItem> ShipmentItems { get; set; }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // If a shared transaction is active and this context hasn't joined it yet, join it
        if (_transactionManager.CurrentTransaction is not null
            && Database.CurrentTransaction is null)
        {
            await Database.UseTransactionAsync(
                _transactionManager.CurrentTransaction.GetDbTransaction(),
                cancellationToken);
        }

        return await base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(DbConsts.ShipmentsSchemaName);
    }
}
```

Apply the same override to every participating module's DbContext (`CarriersDbContext`, `StocksDbContext`, etc.).

### Handler Usage

```csharp
public async ValueTask<Result<ShipmentResponse>> HandleAsync(
    CreateShipmentRequest request,
    CancellationToken cancellationToken)
{
    // Begin transaction on one DbContext — all others will join via TransactionManager
    var transaction = await shipmentsContext.Database
        .BeginTransactionAsync(cancellationToken);
    transactionManager.SetTransaction(transaction);

    try
    {
        // Each SaveChangesAsync call joins the shared transaction automatically
        stockItem.Reserve(request.Quantity);
        await stocksContext.SaveChangesAsync(cancellationToken);

        var shipment = Shipment.Create(request);
        await shipmentsContext.Shipments.AddAsync(shipment, cancellationToken);
        await shipmentsContext.SaveChangesAsync(cancellationToken);

        carrier.RegisterShipment(shipment.Id);
        await carriersContext.SaveChangesAsync(cancellationToken);

        await transactionManager.CommitTransactionAsync(cancellationToken);

        return shipment.MapToResponse();
    }
    catch
    {
        await transactionManager.RollbackTransactionAsync(cancellationToken);
        throw;
    }
}
```

**Advantages:** ACID guarantees; simple error handling (one rollback); linear, predictable flow.  
**Drawbacks:** handler must inject all participating DbContexts (tight coupling); breaks module independence; impossible to extract to microservices without rewriting.

> **CRITICAL — same-connection requirement:** `Database.UseTransactionAsync(...GetDbTransaction())` works only when every participating DbContext shares the **same underlying database connection** — not just the same database server or database name. Concretely:
>
> - All module DbContexts must use the **same connection string** (or a connection string that resolves to the same pooled connection).
> - This is INCOMPATIBLE with the per-module separate-DB-user approach shown in Strategy 5 of [query-strategies.md](query-strategies.md) (where each module has its own connection string and DB user). Those separate connections cannot join a shared `IDbContextTransaction`.
> - The Reporting Module pattern (separate `reporting_user` connection string) is for read-only reporting queries only — NOT for shared write transactions.
>
> If your modules already use per-module connection strings with different DB users, you cannot use `TransactionManager` for shared writes. Use a saga/process manager instead — see [dotnet-messaging](../../dotnet-messaging/SKILL.md).
>
> Additionally, this technique is ONLY valid within the SAME physical database. It does NOT span separate databases or servers.

---

## 3. Strong vs Eventual — Decision Framework

| Scenario | Recommended Strategy | Reason |
|---|---|---|
| Financial transaction (debit + credit) | Strong | Money must not be partially applied |
| Inventory reservation (prevent oversell) | Strong | Stock count must be exact at commit time |
| Booking / seat reservation | Strong | Must prevent double-booking atomically |
| Order processing + carrier notification | Eventual | Carrier notification can be retried |
| Analytics / reporting lag | Eventual | Seconds/minutes of lag is acceptable |
| Email / push notifications | Eventual | Retry is safe; slight delay is fine |
| Cross-module data synchronization | Eventual | Denormalized copies can lag briefly |

**Key insight:** if a failure in one module should NOT prevent the initiating operation from succeeding, use eventual consistency. Reserve strong consistency for cases where the invariant cannot tolerate even momentary inconsistency.

In practice, use a **hybrid approach**: strong for financial/inventory/booking; eventual for notifications, analytics, and secondary data sync.
