# EF Core Performance Patterns

Provider-neutral performance patterns for EF Core. Provider-specific column types and
indexes live in `dotnet-oracle` / `dotnet-postgres`.

## 1. AsNoTracking — read-only queries

Always disable change tracking for reads that do not mutate entities.

```csharp
var companies = await _context.Companies
    .AsNoTracking()
    .Where(c => c.IsActive)
    .Select(c => new CompanyListItem(c.Id, c.Name, c.IsActive))
    .ToListAsync(cancellationToken);
```

Use `AsNoTrackingWithIdentityResolution` when the result graph contains repeated
references to the same entity (avoids duplicate objects while still skipping tracking).

## 2. AsSplitQuery — multiple collection Includes

Multiple `Include` calls on collections produce a cartesian JOIN that multiplies rows.
Split the queries instead.

```csharp
var company = await _context.Companies
    .AsSplitQuery()              // one SQL query per Include
    .Include(c => c.Contracts)
    .Include(c => c.Employees)
    .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
```

> Note: split queries run in separate round-trips; they are consistent within the same
> transaction but not necessarily consistent with each other if data changes between them.

## 3. IDbContextFactory — parallel contexts

`DbContext` is NOT thread-safe. When you need concurrent queries, create an independent
context per branch via `IDbContextFactory<T>`.

```csharp
public sealed class DashboardQueryHandler
{
    private readonly IDbContextFactory<AppDbContext> _contextFactory;

    public DashboardQueryHandler(IDbContextFactory<AppDbContext> contextFactory)
        => _contextFactory = contextFactory;

    public async Task<DashboardResponse> Handle(CancellationToken cancellationToken)
    {
        await using var ctx1 = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var ctx2 = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var activeTask   = ctx1.Companies.AsNoTracking().CountAsync(c => c.IsActive, cancellationToken);
        var contractTask = ctx2.Contracts.AsNoTracking().CountAsync(c => c.EndDate > DateTime.UtcNow, cancellationToken);

        await Task.WhenAll(activeTask, contractTask);

        return new DashboardResponse(activeTask.Result, contractTask.Result);
    }
}
```

Register with `AddDbContextFactory<T>` instead of (or alongside) `AddDbContext<T>`.

## 4. ExecuteUpdateAsync / ExecuteDeleteAsync — bulk mutations (EF Core 7+)

Never load entities into memory just to update or delete them in a loop.

```csharp
// Bulk update — single SQL statement
await _context.Companies
    .Where(c => c.ContractEndDate < DateTime.UtcNow && c.IsActive)
    .ExecuteUpdateAsync(s => s
        .SetProperty(c => c.IsActive, false)
        .SetProperty(c => c.ModifiedAtUtc, DateTime.UtcNow),
        cancellationToken);

// Bulk delete
await _context.Companies
    .Where(c => c.DeletedAt != null && c.DeletedAt < cutoffDate)
    .ExecuteDeleteAsync(cancellationToken);
```

> These bypass change tracking and interceptors — if you need audit events, use a
> SaveChanges interceptor pattern instead.

## 5. Compiled queries — hot paths

Pre-compile frequently executed queries so EF skips the expression-tree-to-SQL
translation on every call.

```csharp
private static readonly Func<AppDbContext, Guid, Task<Company?>>
    GetByIdCompiled = EF.CompileAsyncQuery(
        (AppDbContext ctx, Guid id) =>
            ctx.Companies.FirstOrDefault(c => c.Id == id));

// Usage inside a handler
var company = await GetByIdCompiled(_context, companyId);
```

Use only for genuinely hot paths (called thousands of times per second). The compiled
delegate is static — it captures no instance state.

## Checklist

- [ ] Every EF read uses `AsNoTracking()` or `AsNoTrackingWithIdentityResolution`.
- [ ] Multiple collection Includes use `AsSplitQuery()`.
- [ ] Parallel branches use `IDbContextFactory`, not a shared context.
- [ ] Mass updates/deletes use `ExecuteUpdateAsync`/`ExecuteDeleteAsync`.
- [ ] Hot-path queries are compiled with `EF.CompileAsyncQuery`.
- [ ] No provider-specific column types or syntax in this file.
