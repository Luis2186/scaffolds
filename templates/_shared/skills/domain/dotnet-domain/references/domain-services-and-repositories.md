# Domain Services and Repositories

Two patterns from DDD that are FREQUENTLY OVERUSED in .NET projects. Both have a place. Both are easy to misapply. The rule: introduce ONLY when a real need cannot be met more simply.

## Domain Services

A domain service holds logic that:
- Belongs to the DOMAIN (not infrastructure, not application orchestration).
- Spans TWO OR MORE aggregates.
- Cannot live naturally inside any one of them.

### When YES

```csharp
// Cross-aggregate rule: a customer can be upgraded to Premium only if
// they are active AND have at least N completed orders in the last year.
namespace MyApp.Modules.Sales.Domain.Services;

public sealed class CustomerUpgradeService
{
    public Result UpgradeToPremium(
        Customer customer,
        IReadOnlyCollection<Order> recentOrders,
        DateTimeOffset now)
    {
        if (!customer.IsActive)
            return CustomerErrors.NotActive;

        var completedRecent = recentOrders.Count(o =>
            o.Status == OrderStatus.Shipped &&
            o.CreatedAt > now.AddYears(-1));

        if (completedRecent < 5)
            return CustomerErrors.NotEnoughCompletedOrders;

        customer.UpgradeToPremium(now);
        return Result.Success();
    }
}
```

Notes:
- Lives in `Domain/Services/`.
- Stateless. NO dependencies on infrastructure (`DbContext`, HTTP clients).
- Takes the aggregates and any other needed inputs; returns a `Result`.
- Performs the cross-aggregate rule check, then DELEGATES the mutation to the aggregate's method.

### When NO

- The rule lives inside ONE aggregate. Then it's an entity method, not a service.
- The rule involves I/O (DB queries, external calls). Then it's an Application handler, not a Domain service.
- The "service" only forwards calls to repositories without business logic. Then it's procedural orchestration — move it to the handler.

Most modules have FEW domain services. Most rules live inside aggregates.

## Repository Interfaces

The classic DDD pattern: define `IXRepository` in Domain, implement in Infrastructure. EF Core makes this LESS necessary than it used to be — `DbContext` IS already a Unit of Work and `DbSet<T>` IS already a repository.

### The default: NO repository

```csharp
// Application/Orders/CreateOrder/CreateOrderCommandHandler.cs
internal sealed class CreateOrderCommandHandler(
    AppDbContext db,
    TimeProvider timeProvider) : ICommandHandler<CreateOrderCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct)
    {
        var referenceExists = await db.Orders
            .AnyAsync(o => o.CustomerId == CustomerId.From(command.CustomerId)
                        && o.Reference == command.Reference, ct);

        if (referenceExists)
            return OrderErrors.ReferenceAlreadyTaken(command.Reference);

        var order = Order.Create(
            CustomerId.From(command.CustomerId),
            command.Reference,
            command.Notes,
            timeProvider.GetUtcNow());

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        return order.Id.Value;
    }
}
```

The handler talks to `DbContext` directly. The "repository" is the `DbSet<Order>`. No interface, no extra layer, no extra test ceremony.

### When YES — introduce a repository interface

Three legitimate cases:

1. **A non-trivial query is reused across multiple handlers** and re-writing the LINQ would duplicate KNOWLEDGE (not just code).

   ```csharp
   public interface IOrderRepository
   {
       Task<IReadOnlyList<Order>> GetActiveOrdersForCustomerWithLinesAsync(
           CustomerId customerId, CancellationToken ct);
   }
   ```

   The method name encodes a business concept ("active orders with lines"). Reuse becomes safe; a bug in the query is fixed in one place.

2. **A transactional pattern crosses several DbSets** in a way that benefits from encapsulation (rare in vertical slices).

3. **The query benefits from a test fake** — usually only when the query is complex enough that integration testing it is slow. Otherwise use Testcontainers against the real DB.

### When NO

- Simple CRUD operations (`Add`, `Update`, `Remove`, `FindById`). `DbSet<T>` is enough.
- "We always use repositories" — cargo cult.
- "We might need to swap EF Core for another ORM" — premature flexibility. Wait for a concrete plan.

### Repository pattern (when justified)

```csharp
// Domain/Orders/IOrderRepository.cs
namespace MyApp.Modules.Sales.Domain.Orders;

public interface IOrderRepository
{
    Task<IReadOnlyList<Order>> GetActiveOrdersForCustomerWithLinesAsync(
        CustomerId customerId, CancellationToken ct);
}
```

```csharp
// Infrastructure/Persistence/Repositories/OrderRepository.cs
namespace MyApp.Modules.Sales.Infrastructure.Persistence.Repositories;

internal sealed class OrderRepository(AppDbContext db) : IOrderRepository
{
    public async Task<IReadOnlyList<Order>> GetActiveOrdersForCustomerWithLinesAsync(
        CustomerId customerId, CancellationToken ct)
    {
        return await db.Orders
            .Include(o => o.Lines)
            .Where(o => o.CustomerId == customerId && o.Status != OrderStatus.Cancelled)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(ct);
    }
}
```

Registered in the module's DI:

```csharp
services.AddScoped<IOrderRepository, OrderRepository>();
```

The interface lives in Domain. The implementation lives in Infrastructure. The handler depends on the interface.

## The line between "repository" and "anti-pattern"

The repository interface MUST expose business concepts, not generic CRUD verbs. Smell tests:

- ❌ `IXRepository.GetById`, `Add`, `Update`, `Remove` — that's just `DbSet<X>`. Drop the repository.
- ❌ `IXRepository.Where(Expression<Func<X, bool>>)` — a generic predicate. That's `DbSet<X>` in disguise.
- ✅ `IXRepository.GetActiveOrdersForCustomerWithLines(CustomerId)` — encodes a business concept. Adds value.

## What NOT to do

- ❌ Create a repository per aggregate "for consistency". Each one is a decision.
- ❌ Repository methods that return `IQueryable<T>`. The point of a repository is to encapsulate the query — leaking `IQueryable<T>` defeats it.
- ❌ Inject `IRepository<T>` generics. Use specific interfaces with named methods.
- ❌ Put business logic inside the repository ("the repository validates the order before inserting"). That's the aggregate's job.
- ❌ Build a "UnitOfWork" service on top of `DbContext`. `DbContext` already is one.
- ❌ Introduce Domain services as wrappers around handlers ("`OrderDomainService.CreateOrder` calls `CreateOrderCommandHandler.Handle`"). The handler IS the orchestration.

## Decision flow for "should I extract this?"

1. Is the logic IN one aggregate? → put it in the entity method.
2. Does it CROSS aggregates AND has no I/O? → Domain Service.
3. Does it CROSS aggregates AND requires I/O? → Application handler. Coordinate via events for downstream effects.
4. Is the query expressible inline and used in one place? → use `DbContext` directly in the handler.
5. Is the query reused, named after a business concept, complex enough to warrant a name? → Repository interface in Domain, implementation in Infrastructure.
6. Anything else → reconsider whether the abstraction is needed at all.
