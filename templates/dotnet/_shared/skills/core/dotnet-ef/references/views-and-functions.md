# Views, Stored Procedures & DB Functions in EF Core

Provider-neutral patterns. SQL syntax in examples is generic; provider-specific
DDL (PostgreSQL `LANGUAGE plpgsql`, Oracle `LANGUAGE`, etc.) lives in the provider skills.

---

## 1. SQL Views — keyless entities

Map a view to a keyless entity so EF treats it as a read-only `IQueryable`.

```csharp
// 1. Result model — no primary key.
public class OrderSummary
{
    public string CustomerName { get; set; } = null!;
    public decimal TotalAmount  { get; set; }
    public int     OrderCount   { get; set; }
}

// 2. DbContext registration.
public class StoreDbContext : DbContext
{
    public DbSet<OrderSummary> OrderSummaries { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OrderSummary>()
            .HasNoKey()
            .ToView("order_summaries");   // view name in the database
    }
}
```

Usage:

```csharp
var summaries = await _context.OrderSummaries
    .AsNoTracking()
    .Where(s => s.TotalAmount > 1000m)
    .ToListAsync(ct);
```

> Views are read-only — EF will not track changes or generate INSERT/UPDATE/DELETE.
> `AsNoTracking()` is still good practice to make intent explicit.

---

## 2. Stored Procedures — ExecuteSqlAsync

Use `Database.ExecuteSqlAsync` (interpolated — safe) or `ExecuteSqlRawAsync`
(parameterized) to call stored procedures that do not return rows.

```csharp
// Interpolated form — EF parameterizes automatically.
await _context.Database.ExecuteSqlAsync(
    $"CALL archive_expired_orders({cutoffDate})",
    ct);

// Explicit parameters form.
await _context.Database.ExecuteSqlRawAsync(
    "CALL archive_expired_orders({0})",
    cutoffDate);
```

To call a stored procedure that RETURNS a result set, use `FromSql` on a keyless
entity (same as the view pattern above — just point `ToView` at the proc name or
use `FromSql` directly):

```csharp
var results = await _context.OrderSummaries
    .FromSql($"SELECT * FROM get_order_summaries({customerId})")
    .ToListAsync(ct);
```

> `FromSql` must receive an interpolated string or a `DbParameter` collection —
> NEVER raw string concatenation.

---

## 3. Table-Valued Functions — HasDbFunction + FromExpression

Table-valued functions (TVFs) return a result set and compose naturally in LINQ.

```csharp
public class ProductSales
{
    public string ProductName { get; set; } = null!;
    public decimal TotalSales { get; set; }
}

public class StoreDbContext : DbContext
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Map the CLR method to the database function name.
        modelBuilder.HasDbFunction(() => GetProductSales(default))
            .HasName("get_product_sales");
    }

    // CLR stub — EF translates calls to this method into SQL function calls.
    public IQueryable<ProductSales> GetProductSales(int categoryId)
        => FromExpression(() => GetProductSales(categoryId));
}
```

Usage — composes with LINQ:

```csharp
var top = await _context
    .GetProductSales(categoryId: 3)
    .Where(p => p.TotalSales > 5000m)
    .OrderByDescending(p => p.TotalSales)
    .Take(10)
    .ToListAsync(ct);
```

---

## 4. Scalar Functions — static stub + HasDbFunction

Scalar functions return a single value and are used inline in LINQ predicates.

```csharp
public class StoreDbContext : DbContext
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDbFunction(
            typeof(StoreDbContext).GetMethod(
                nameof(GetCustomerLifetimeValue),
                new[] { typeof(int) })!)
            .HasName("get_customer_lifetime_value");
    }

    // Static — never called directly; EF proxies to the DB function.
    public static decimal GetCustomerLifetimeValue(int customerId)
        => throw new NotImplementedException();
}
```

Usage in a LINQ filter:

```csharp
var highValueCustomers = await _context.Customers
    .Where(c => StoreDbContext.GetCustomerLifetimeValue(c.Id) > 10_000m)
    .ToListAsync(ct);
```

---

## Checklist

- [ ] Views mapped with `HasNoKey().ToView(...)` — no migration needed for existing views.
- [ ] Stored procs called via `ExecuteSqlAsync` (interpolated) or `ExecuteSqlRawAsync` (explicit params) — never string concatenation.
- [ ] TVFs registered with `HasDbFunction` + `FromExpression`; scalar functions with a static stub.
- [ ] Keyless entities always queried with `AsNoTracking()`.
- [ ] No provider-specific column types or DDL syntax in configuration code.
