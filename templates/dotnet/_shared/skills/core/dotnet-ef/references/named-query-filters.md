# Named Query Filters (EF Core 10+)

Provider-neutral. EF Core 10 renamed "global query filters" to **named query filters**,
allowing multiple independent filters per entity with selective bypass.

## Single-filter (pre-EF 10 style — avoid for new code)

```csharp
modelBuilder.Entity<Article>()
    .HasQueryFilter(a => !a.IsDeleted);
```

Only one filter can exist per entity this way. Adding a second call silently replaces the first.

## Multiple named filters (EF Core 10+)

```csharp
public class CatalogDbContext : DbContext
{
    // Expose names as constants — avoids typos and enables refactoring.
    public const string SoftDeleteFilter = nameof(SoftDeleteFilter);
    public const string TenantFilter     = nameof(TenantFilter);

    private readonly Guid? _currentTenantId;

    public CatalogDbContext(
        DbContextOptions<CatalogDbContext> options,
        ITenantService tenantService) : base(options)
    {
        _currentTenantId = tenantService.GetCurrentTenantId();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Article>()
            .HasQueryFilter(SoftDeleteFilter, a => !a.IsDeleted)
            .HasQueryFilter(TenantFilter,     a => a.TenantId == _currentTenantId);
    }
}
```

Both filters are applied automatically to every LINQ query that touches `Article`.

## Bypass all filters

```csharp
// Returns ALL articles regardless of soft-delete or tenant.
var all = await _context.Articles
    .IgnoreQueryFilters()
    .ToListAsync(ct);
```

## Bypass a specific filter

Pass filter name(s) as a params array:

```csharp
// Admin view: see soft-deleted but still scoped to current tenant.
var deleted = await _context.Articles
    .IgnoreQueryFilters([CatalogDbContext.SoftDeleteFilter])
    .Where(a => a.IsDeleted)
    .ToListAsync(ct);
```

## Registration pattern

**Static / soft-delete filters** (e.g. `a => !a.IsDeleted`) are safe inside
`IEntityTypeConfiguration<T>.Configure` — they close over no context state.

**Context-level state filters** (e.g. tenant ID from a `DbContext` field) MUST be
defined in `OnModelCreating` — the `DbContext` instance is available there. Inside
`IEntityTypeConfiguration<T>.Configure` there is NO `DbContext` instance; closures
over context fields will fail or produce wrong results.

```csharp
// CORRECT — context-level state filter in OnModelCreating (DbContext has the instance)
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Article>()
        .HasQueryFilter(SoftDeleteFilter, a => !a.IsDeleted)          // safe anywhere
        .HasQueryFilter(TenantFilter,     a => a.TenantId == _currentTenantId); // needs context
}

// WRONG — tenant filter inside IEntityTypeConfiguration<Article>
// _currentTenantId is a DbContext field; the config class has no access to it.
```

Keep filter expressions simple — avoid closures over complex objects; use injected scalar values only.

## Checklist

- [ ] Named filters used whenever an entity carries more than one cross-cutting rule.
- [ ] Filter names are `public const string` fields on the `DbContext`.
- [ ] `IgnoreQueryFilters(["Name"])` used for selective bypass (not the no-arg overload).
- [ ] No filter expression closes over a mutable property — only injected scalars (tenant ID, etc.).
