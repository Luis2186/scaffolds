# Cross-Schema Query Strategies

Five patterns for reading data that spans module schemas in a Modular Monolith. Pick one based on the Decision Gates in SKILL.md.

---

## 1. Inter-Module API Calls (PublicApi)

Each module exposes a stable interface; consuming modules call it through DI. Simplest approach — respects boundaries, type-safe, easy to mock. Watch N+1 when enriching lists.

```csharp
// Source module — public contract
public interface ICarrierModuleApi
{
    Task<CarrierDetailsResponse?> GetCarrierByNameAsync(
        string carrierName,
        CancellationToken cancellationToken = default);
}

// Consuming module — handler combining data from multiple PublicApis
internal sealed class GetShipmentDetailsHandler(
    ShipmentsDbContext context,
    ICarrierModuleApi carrierApi,
    IStockModuleApi stockApi)
{
    public async ValueTask<Result<ShipmentDetailsResponse>> HandleAsync(
        string shipmentNumber,
        CancellationToken cancellationToken)
    {
        // 1. Query own schema
        var shipment = await context.Shipments
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Number == shipmentNumber, cancellationToken);

        if (shipment is null)
            return ShipmentErrors.NotFound(shipmentNumber);

        // 2. Call other modules via their PublicApi — never their DbContext
        var carrierDetails = await carrierApi.GetCarrierByNameAsync(
            shipment.Carrier, cancellationToken);

        var stockLevels = new Dictionary<string, int>();
        foreach (var item in shipment.Items)
        {
            var stockResponse = await stockApi.GetStockLevelAsync(item.Product, cancellationToken);
            if (stockResponse.IsSuccess)
                stockLevels[item.Product] = stockResponse.Quantity;
        }

        // 3. Compose response in application layer
        return new ShipmentDetailsResponse
        {
            ShipmentNumber = shipment.Number,
            OrderId = shipment.OrderId,
            Status = shipment.Status.ToString(),
            CreatedAt = shipment.CreatedAt,
            Carrier = carrierDetails,
            Items = shipment.Items.Select(i => new ShipmentItemDetails
            {
                Product = i.Product,
                Quantity = i.Quantity,
                CurrentStockLevel = stockLevels.GetValueOrDefault(i.Product, 0)
            }).ToList()
        };
    }
}
```

**When to use:** few modules, low N, simple queries, or when you can batch/cache the secondary calls.

---

## 2. Denormalization via Integration Events (Eventual Consistency)

Publisher module emits an event when data changes; consuming module stores a local copy. Queries hit only one schema — no runtime dependency on other modules.

```csharp
// Publisher: emit event when source data changes
public sealed record CarrierUpdatedEvent(
    Guid CarrierId,
    string CarrierName,
    string ContactEmail,
    bool IsActive) : IEvent;

internal sealed class UpdateCarrierHandler(
    CarriersDbContext context,
    IEventPublisher eventPublisher) : IUpdateCarrierHandler
{
    public async ValueTask<Result<CarrierResponse>> HandleAsync(
        UpdateCarrierRequest request,
        CancellationToken cancellationToken)
    {
        var carrier = await context.Carriers
            .FirstOrDefaultAsync(c => c.Id == request.CarrierId, cancellationToken);

        if (carrier is null)
            return CarrierErrors.NotFound(request.CarrierId);

        carrier.ContactEmail = request.ContactEmail;
        carrier.PhoneNumber = request.PhoneNumber;
        carrier.IsActive = request.IsActive;

        // Publish before SaveChanges — Outbox writes in the same transaction
        await eventPublisher.PublishAsync(new CarrierUpdatedEvent(
            carrier.Id, carrier.Name, carrier.ContactEmail, carrier.IsActive),
            cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
        return carrier.MapToResponse();
    }
}

// Consumer: update local read-model copy
internal sealed class UpdateShipmentCarrierDetailsEventHandler(
    ShipmentsDbContext context,
    TimeProvider timeProvider)
    : IEventHandler<CarrierUpdatedEvent>
{
    public async Task HandleAsync(
        CarrierUpdatedEvent @event,
        CancellationToken cancellationToken)
    {
        var shipments = await context.Shipments
            .Where(s => s.CarrierName == @event.CarrierName)
            .ToListAsync(cancellationToken);

        foreach (var shipment in shipments)
        {
            shipment.CarrierContactEmail = @event.ContactEmail;
            shipment.UpdatedAt = timeProvider.GetUtcNow();
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
```

**When to use:** read-perf critical, data changes infrequently, eventual consistency is acceptable.  
**Trade-offs:** data duplication, need Outbox + idempotent consumers. See [dotnet-messaging](../../dotnet-messaging/SKILL.md).

---

## 3. Database Views (Read-Only, Reporting)

A SQL view joins tables across schemas at the DB level. Map to a keyless entity in a dedicated `ReadModelsDbContext`. Performance is excellent; but it breaks module boundaries at the DB layer — restrict to a Reporting module.

```sql
-- Migration: create view joining two schemas
CREATE VIEW shipments_report_view AS
SELECT
    s.Id,
    s.Number,
    s.OrderId,
    s.Status,
    s.CreatedAt,
    c.Name              AS CarrierName,
    c.ContactEmail      AS CarrierContactEmail,
    c.PhoneNumber       AS CarrierPhoneNumber,
    c.IsActive          AS CarrierIsActive
FROM Shipments.Shipments s
LEFT JOIN Carriers.Carriers c ON s.Carrier = c.Name
WHERE c.IsActive = 1;
```

```csharp
// Read-only entity — no key, no tracking
public class ShipmentWithCarrier
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public string OrderId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string CarrierName { get; set; } = string.Empty;
    public string CarrierContactEmail { get; set; } = string.Empty;
    public string CarrierPhoneNumber { get; set; } = string.Empty;
    public bool CarrierIsActive { get; set; }
}

// Dedicated read DbContext — separate from any module's write DbContext
public class ReadModelsDbContext(DbContextOptions<ReadModelsDbContext> options)
    : DbContext(options)
{
    public DbSet<ShipmentWithCarrier> ShipmentsWithCarriers { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ShipmentWithCarrier>()
            .HasNoKey()
            .ToView("shipments_report_view");
    }
}

// Handler query
var shipments = await context.ShipmentsWithCarriers
    .OrderByDescending(s => s.CreatedAt)
    .Take(request.PageSize)
    .ToListAsync(cancellationToken);
```

**When to use:** reporting/analytics where performance is critical and microservice extraction is not imminent.  
**Enforcement:** architecture tests (NetArchTest) must assert only the Reporting module's DbContext can reference views spanning other schemas. See [vsa-architecture](../../vsa-architecture/SKILL.md).

---

## 4. Composite View / BFF

A dedicated aggregation service sits between the frontend and the Modular Monolith. It calls each module's HTTP endpoints and composes a unified response. Optional: use YARP as an API Gateway to route to it.

```csharp
public class ShipmentDashboardService(IHttpClientFactory httpClientFactory)
{
    public async Task<ShipmentDashboardResponse> GetDashboardAsync(
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient("ModularMonolith");

        // Fan out to each module's endpoint — no cross-schema queries
        var shipmentsTask = client.GetFromJsonAsync<List<ShipmentResponse>>(
            "/api/shipments?pageSize=10", cancellationToken);
        var carriersTask = client.GetFromJsonAsync<List<CarrierResponse>>(
            "/api/carriers", cancellationToken);
        var stocksTask = client.GetFromJsonAsync<StockSummaryResponse>(
            "/api/stocks/summary", cancellationToken);

        await Task.WhenAll(shipmentsTask, carriersTask, stocksTask);

        return new ShipmentDashboardResponse
        {
            Shipments = shipmentsTask.Result ?? [],
            Carriers  = carriersTask.Result  ?? [],
            Stock     = stocksTask.Result
        };
    }
}
```

**When to use:** complex UI requirements, many modules, or when you want to reduce the number of round-trips from the browser.  
**Trade-offs:** additional service to deploy/maintain; network overhead; possible logic duplication. Consider GraphQL (HotChocolate) for flexible field selection.

---

## 5. Reporting / Analysis Module

A dedicated Reporting module is the ONLY module permitted to query multiple schemas directly — the controlled exception to the boundary rule. All other modules use per-module DB users with schema-scoped grants; the Reporting user gets read access to all schemas.

```json
// appsettings.json — per-module connection strings with restricted DB users
{
  "ConnectionStrings": {
    "Shipments": "Server=...;Database=ModularMonolith;User Id=shipments_user;Password=***;",
    "Carriers":  "Server=...;Database=ModularMonolith;User Id=carriers_user;Password=***;",
    "Stocks":    "Server=...;Database=ModularMonolith;User Id=stocks_user;Password=***;",
    "Reporting": "Server=...;Database=ModularMonolith;User Id=reporting_user;Password=***;"
  }
}
```

Grant example (SQL):
```sql
-- reporting_user gets read-only access to all schemas
GRANT SELECT ON ALL TABLES IN SCHEMA Shipments TO reporting_user;
GRANT SELECT ON ALL TABLES IN SCHEMA Carriers  TO reporting_user;
GRANT SELECT ON ALL TABLES IN SCHEMA Stocks    TO reporting_user;

-- Each module user accesses only its own schema
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA Shipments TO shipments_user;
```

**Enforcement:** architecture tests must assert that `ReportingDbContext` (or equivalent) exists only inside the Reporting module assembly, and that no other module references it. See [vsa-architecture](../../vsa-architecture/SKILL.md).

**When to use:** centralized reporting/BI, complex cross-module aggregations where view-level access and dedicated queries are needed.  
**Drawbacks:** schema changes in any module can break reports; requires discipline and CI enforcement.
