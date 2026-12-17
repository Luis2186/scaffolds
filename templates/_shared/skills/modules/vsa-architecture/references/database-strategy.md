# Database Strategy

Single source of truth: EF Core code-first. The specific provider (Oracle, PostgreSQL, SQL Server, ...) and any provider-specific gotchas are owned by the project (see project overrides like `CLAUDE.md`) and by the matching provider skill (e.g. `dotnet-oracle` for Oracle, `dotnet-postgres` for PostgreSQL). Patterns below are provider-neutral.

## Source of truth

- Entities in `Domain` define shape and behavior.
- `IEntityTypeConfiguration<T>` in `Infrastructure/Persistence/EntityConfigurations/` declares EF mappings (column types, lengths, indexes, FKs, check constraints).
- `dotnet ef migrations add` generates the migration. Reviewed by hand before commit.
- Reviewing the generated migration is MANDATORY — auto-generated migrations are NOT authoritative until a human reads them.

NO `.sql` DDL files exist outside generated migrations.

## DbContext per module

Each module owns its own DbContext over its own tables. Modules MUST NOT share a DbContext.

```csharp
// {RootNamespace}.Modules.{Module}.Infrastructure/Persistence/{Module}DbContext.cs
namespace {RootNamespace}.Modules.{Module}.Infrastructure.Persistence;

public sealed class {Module}DbContext(DbContextOptions<{Module}DbContext> options)
    : DbContext(options)
{
    public DbSet<{Aggregate}> {Aggregate}s => Set<{Aggregate}>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Replace "APP" with the project's chosen schema name.
        modelBuilder.HasDefaultSchema("APP");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof({Module}DbContext).Assembly);
    }
}
```

Migrations are generated **per DbContext**:

```powershell
dotnet ef migrations add Initial{Module} `
    --project src/Modules/{Module}/{RootNamespace}.Modules.{Module}.Infrastructure `
    --startup-project src/{RootNamespace}.Migrations `
    --context {Module}DbContext `
    --output-dir Persistence/Migrations
```

## Column naming convention

Default to **snake_case** if the project uses `EFCore.NamingConventions` + `UseSnakeCaseNamingConvention()`. Otherwise default to whatever the project already uses. Whatever the choice, be consistent.

- Tables: plural (`orders`, `order_lines`, `audit_log`).
- Columns: `created_at`, `email_lower`.
- Primary keys: `id` (column name), mapped from a strongly-typed `{Aggregate}Id` value object.
- Foreign keys: `{table_singular}_id` (e.g. `customer_id`, `parent_order_id`).
- Indexes: `ix_{table}_{columns}`. Unique: `uk_{table}_{columns}`. Check: `ck_{table}_{purpose}`.
- Names enforced explicitly in `IEntityTypeConfiguration<T>`. Do not rely on EF defaults.
- Respect the project's identifier-length policy (some shops cap at 30 chars for legacy tool compatibility even when the provider allows more).

## Strongly-typed ID conversion

```csharp
// Infrastructure/Persistence/EntityConfigurations/OrderConfiguration.cs
namespace {RootNamespace}.Modules.Sales.Infrastructure.Persistence.EntityConfigurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Id)
            .HasConversion(id => id.Value, value => OrderId.From(value))
            .HasColumnName("id")
            .ValueGeneratedNever();   // App generates Guid before insert

        builder.Property(o => o.Reference)
            .HasColumnName("reference")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(o => o.Notes)
            .HasColumnName("notes")
            .HasMaxLength(1000);

        builder.Property(o => o.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .IsRequired();

        builder.HasIndex(o => new { o.CustomerId, o.Reference })
            .IsUnique()
            .HasDatabaseName("uk_orders_customer_ref");
    }
}
```

For provider-specific column types (e.g. Oracle `RAW(16)` for `Guid`), see the provider skill.

## Invariants: Domain over DB

Domain invariants are enforced in the Domain layer. Check constraints in the database are a SAFETY NET, not the primary enforcement:

- Append-only tables (e.g. `audit_log`) have no public setters, no `Update`/`Delete` methods on the entity. Repository exposes only `Add`.
- Email lowercasing → `User.Create(email)` normalizes via `email.ToLowerInvariant()`, then a regular unique index on the lowercased value.
- Consistency between fields (e.g. `IsActive=false` ⇒ `DeactivatedAt` must be set) → atomic mutator on the entity (`User.Deactivate(timestamp)`).
- "No self-reference" or value-set checks → factory methods throw `DomainException`.

Check constraints when the provider supports them:

```csharp
builder.ToTable("order_lines", t =>
    t.HasCheckConstraint("ck_order_lines_qty_positive", "quantity > 0"));
```

## Raw SQL: when allowed

`migrationBuilder.Sql(...)` is allowed ONLY for things EF cannot model:

- Triggers (rare — prefer domain enforcement).
- Virtual / generated / computed columns (provider-specific syntax).
- `GRANT` / `REVOKE` statements (DCL, not DDL — EF does not model them).
- Stored procedures, functions, packages (rare; consider whether the logic should be in code instead).
- Function-based or expression indexes the provider cannot express via Fluent API.

Raw SQL is a deliberate tool, not the default. Every `Sql(...)` call MUST include a comment explaining why EF cannot express the construct.

## Split-schema model (when the project uses it)

Many production deployments separate the role that runs DDL from the role that runs DML:

```
{schema_owner}  →  DDL grants. Used only by {RootNamespace}.Migrations.
{app_role}      →  DML grants only (SELECT, INSERT, UPDATE, DELETE on tables).
                   Used by {RootNamespace}.Host. CANNOT alter schema.
```

Connection strings:

- The Host points to `{app_role}`.
- `{RootNamespace}.Migrations` points to `{schema_owner}`.
- The `{schema_owner}` password MUST NOT be in source control. Use user secrets locally, environment variables in CI/CD, and a vault in production.

Connection string format is provider-specific — see the provider skill (e.g. `dotnet-oracle/assets/connection-strings.examples.txt` for Oracle).

## Testcontainers for integration tests

Integration tests use the `Testcontainers.{Provider}` library with the same image the project runs locally. The container is started once per test session (collection fixture), migrations are applied via `{RootNamespace}.Migrations` against the test container, and the container is disposed at session end.

NO mocks for the database in integration tests. NO in-memory providers — EF behaviors and the real provider's behaviors diverge in ways that break tests that pass in memory and fail in production.

## Edition / feature portability

If the production database has a more restrictive edition than the dev database (e.g. Oracle Standard Edition vs Enterprise, SQL Server Express vs Enterprise), the project's overrides MUST list the FORBIDDEN features for portability. Adopting a feature only available in a higher edition commits the project to that license forever — escalate the decision before proceeding.
