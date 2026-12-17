# PostgreSQL-Specific Patterns

Concrete PostgreSQL patterns for EF Core entity configuration and Dapper raw SQL.
These live here — NOT in dotnet-dapper (which stays engine-agnostic) and NOT in dotnet-ef
(which stays provider-neutral).

## 1. Partial indexes — soft-delete and filtered uniqueness

Index only the rows that queries actually touch. Keeps the index small and queries fast.

```csharp
// In IEntityTypeConfiguration<Company>

// Unique RUT among non-deleted companies only
builder.HasIndex(c => c.Rut)
    .IsUnique()
    .HasFilter("deleted_at IS NULL");

// Fast lookup for active records
builder.HasIndex(c => c.IsActive)
    .HasFilter("is_active = true");
```

## 2. citext — case-insensitive text columns

Enable the `citext` extension once per database, then map columns that need
case-insensitive comparison without function-based indexes.

```sql
-- run once in a migration
CREATE EXTENSION IF NOT EXISTS citext;
```

```csharp
// In IEntityTypeConfiguration<User>
builder.Property(u => u.Email)
    .HasColumnType("citext");   // equality is now case-insensitive at the DB level
```

For dynamic search with Dapper when the column is already `citext`, plain `=` works.
For `varchar` columns, use `ILIKE` with a parameterized pattern:

```csharp
const string sql = """
    SELECT id, name, rut
    FROM companies.companies
    WHERE (name ILIKE @Search OR rut ILIKE @Search)
      AND deleted_at IS NULL
    ORDER BY name
    FETCH FIRST @PageSize ROWS ONLY
    """;

var results = await connection.QueryAsync<CompanyRow>(
    sql,
    new { Search = $"%{query.Search}%", PageSize = query.PageSize });
```

**Never** do `LOWER(name) = LOWER(@p)` — it prevents index use.

## 3. JSONB column + GIN index

```csharp
// In IEntityTypeConfiguration<Product>
builder.Property(p => p.Metadata)
    .HasColumnType("jsonb");
```

Add a GIN index for queries that search inside the JSON via a migration:

```csharp
// IMPORTANT: CREATE INDEX CONCURRENTLY cannot run inside a transaction block.
// EF Core wraps migrations in a transaction by default — you MUST pass
// suppressTransaction: true, or the migration will fail.
migrationBuilder.Sql("""
    CREATE INDEX CONCURRENTLY IF NOT EXISTS idx_products_metadata_gin
    ON catalog.products USING GIN (metadata);
    """, suppressTransaction: true);
```

> **GIN operator class — choose deliberately:**
>
> | Operator class | Supported operators | Index size | When to use |
> |---|---|---|---|
> | `jsonb_ops` (default) | `@>`, `?`, `?|`, `?&`, `@@` | Larger | Key-existence queries (`?`) + containment (`@>`) |
> | `jsonb_path_ops` | `@>`, `@@` only | Smaller, faster | Containment + jsonpath queries only; no key-existence support |
>
> Omitting the operator class defaults to `jsonb_ops`. Explicitly choose:
> ```sql
> -- jsonb_ops (default — supports ? key-existence):
> CREATE INDEX CONCURRENTLY IF NOT EXISTS idx_products_metadata_gin
>     ON catalog.products USING GIN (metadata jsonb_ops);
>
> -- jsonb_path_ops (smaller/faster, containment + jsonpath only):
> CREATE INDEX CONCURRENTLY IF NOT EXISTS idx_products_metadata_gin
>     ON catalog.products USING GIN (metadata jsonb_path_ops);
> ```

> **`->>` operator does NOT use a GIN index.** The `->>` text-extraction operator
> (`metadata->>'sku'`) in a `WHERE` clause always causes a full table scan. For
> equality searches on an extracted key, create a functional B-tree index:
> ```sql
> CREATE INDEX idx_products_sku ON catalog.products ((metadata->>'sku'));
> ```
> Use `@>` with GIN for containment; use a functional B-tree index for extracted-value equality.

Query into JSONB with Dapper:

```sql
SELECT id, name, metadata->>'sku' AS Sku   -- ->> here is output-only, not a WHERE filter
FROM   catalog.products
WHERE  metadata @> '{"category": "electronics"}'::jsonb;  -- @> uses the GIN index
```

## 4. CTE and window functions — complex reports via Dapper

Use raw SQL via Dapper for anything involving CTEs, `ROW_NUMBER`, `DATE_TRUNC`, or
multi-level aggregations. Keep the SQL in the handler; parameterize every input.

```csharp
const string sql = """
    WITH monthly_counts AS (
        SELECT
            company_id,
            DATE_TRUNC('month', created_at)       AS month,
            COUNT(*)                               AS employee_count,
            ROW_NUMBER() OVER (
                PARTITION BY company_id
                ORDER BY DATE_TRUNC('month', created_at) DESC
            )                                      AS rn
        FROM personnel.employees
        WHERE deleted_at IS NULL
        GROUP BY company_id, DATE_TRUNC('month', created_at)
    )
    SELECT
        c.name                 AS CompanyName,
        mc.month               AS Month,
        mc.employee_count      AS EmployeeCount
    FROM monthly_counts mc
    JOIN companies.companies c ON c.id = mc.company_id
    WHERE mc.rn <= @MonthsBack
    ORDER BY c.name, mc.month DESC
    """;

using var connection = _dbConnectionFactory.CreateConnection();
var rows = await connection.QueryAsync<MonthlyReportRow>(sql, new { MonthsBack = 12 });
```

## 5. uuid primary keys

```csharp
// In IEntityTypeConfiguration<Company>
builder.HasKey(c => c.Id);
builder.Property(c => c.Id)
    .HasColumnType("uuid")
    .ValueGeneratedNever();    // app generates via Guid.CreateVersion7() in the factory method
```

## Checklist

- [ ] Soft-delete columns have a partial index with `HasFilter("deleted_at IS NULL")`.
- [ ] Case-insensitive columns use `citext` or `ILIKE` — never `LOWER()` on both sides.
- [ ] JSON fields are `jsonb` + GIN index when queried into.
- [ ] Complex reports use Dapper + raw CTE/window SQL, fully parameterized.
- [ ] PKs are `uuid` with `ValueGeneratedNever()`.
- [ ] Integration tests use `PostgreSqlContainer` with a pinned image version.
- [ ] Slow queries validated with `EXPLAIN (ANALYZE, BUFFERS)` before shipping.
- [ ] Isolation level chosen; REPEATABLE READ / SERIALIZABLE has a bounded retry loop for `SqlState 40001`.
- [ ] `EntityFrameworkCore.Exceptions.PostgreSQL` + `EFCore.NamingConventions` installed.

---

## 6. Transaction isolation in PostgreSQL

PostgreSQL implements only **3 effective isolation levels**:

| SQL Standard Level | PostgreSQL Behavior |
|--------------------|---------------------|
| READ UNCOMMITTED | Silently treated as READ COMMITTED. NEVER rely on it. |
| READ COMMITTED | Default. Prevents dirty reads; non-repeatable reads possible. |
| REPEATABLE READ | Prevents dirty + non-repeatable reads; can abort with `40001`. |
| SERIALIZABLE | Full serial execution simulation; `40001` most likely. |

### Setting isolation level via Npgsql

```csharp
using var conn = await dataSource.OpenConnectionAsync();
using var tx = await conn.BeginTransactionAsync(IsolationLevel.RepeatableRead);

// ... your queries ...

await tx.CommitAsync();
```

### Retry pattern for SqlState 40001

Under REPEATABLE READ or SERIALIZABLE, PostgreSQL may abort a transaction with a serialization error. You MUST catch and retry with bounded retries:

```csharp
const int MaxRetries = 3;
await using var conn = await dataSource.OpenConnectionAsync();

for (int attempt = 0; attempt < MaxRetries; attempt++)
{
    await using var tx = await conn.BeginTransactionAsync(IsolationLevel.Serializable);
    try
    {
        // ... your read + write operations ...
        await tx.CommitAsync();
        break; // success
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure)
    {
        await tx.RollbackAsync();
        if (attempt == MaxRetries - 1) throw;
        await Task.Delay(TimeSpan.FromMilliseconds(50 * (attempt + 1)));
    }
}
```

> For single-row vs multi-row concurrency control decisions (optimistic locking with `xmin` / `rowversion`, pessimistic locking with `SELECT FOR UPDATE`) see [dotnet-ef](../../dotnet-ef/SKILL.md). Apply the PG-specific retry above once you have chosen the isolation level.

---

## 7. CTE chained INSERTs in a transaction

Use a single CTE statement to insert across related tables atomically, avoiding multiple round-trips and keeping foreign key order correct:

```csharp
const string sql = """
    WITH new_parent AS (
        INSERT INTO orders.orders (customer_id, created_at)
        VALUES (@CustomerId, NOW())
        RETURNING id
    ),
    new_detail AS (
        INSERT INTO orders.order_lines (order_id, product_id, quantity, unit_price)
        SELECT
            (SELECT id FROM new_parent),
            @ProductId,
            @Quantity,
            @UnitPrice
        RETURNING id
    )
    SELECT (SELECT id FROM new_parent) AS OrderId,
           (SELECT id FROM new_detail) AS LineId;
    """;

using var conn = _dbConnectionFactory.CreateConnection();
var ids = await conn.QuerySingleAsync(sql, new
{
    CustomerId = command.CustomerId,
    ProductId  = command.ProductId,
    Quantity   = command.Quantity,
    UnitPrice  = command.UnitPrice
});
```

No explicit `BEGIN`/`COMMIT` required — Dapper executes the statement in its own implicit transaction. Wrap in an explicit transaction only if you need to combine it with other statements.

---

## 8. Index caveats

### OR predicate disables both indexes

An `OR` condition across **different** indexed columns forces a sequential scan — PostgreSQL cannot use both indexes in the same branch:

```sql
-- BAD: neither idx_name nor idx_email is used
SELECT id FROM users WHERE name = @Name OR email = @Email;
```

Rewrite as `UNION ALL` so each branch uses its own index:

```sql
-- GOOD: each branch gets a separate index scan
SELECT id FROM users WHERE name  = @Name
UNION ALL
SELECT id FROM users WHERE email = @Email AND name <> @Name;
```

In C# / Dapper:

```csharp
const string sql = """
    SELECT id FROM users WHERE name  = @Term
    UNION ALL
    SELECT id FROM users WHERE email = @Term AND name <> @Term
    """;

var ids = await conn.QueryAsync<Guid>(sql, new { Term = query.Term });
```

### Low-cardinality columns

Boolean, enum-like `status`, or `is_active` columns with only a few distinct values rarely benefit from a plain B-tree index. PostgreSQL may choose a sequential scan anyway because it's cheaper when many rows match. Use a **partial index** instead:

```sql
-- Only index the minority case (active records)
CREATE INDEX idx_users_active ON users(id) WHERE is_active = true;
```

### Partial index recap

See section 1 (Partial indexes) for `HasFilter()` EF Core syntax. Keep partial indexes on the minority predicate (e.g., `deleted_at IS NULL`, `status = 'Pending'`) to minimize index size.

---

## 9. Index design, validation & maintenance

> Complements the index caveats in section 8 (OR-predicate, low-cardinality, partial indexes). This section covers index types, composite ordering, concurrent operations, monitoring, and maintenance.

### Index types — choose deliberately

| Type | Use when |
|------|----------|
| B-tree (default) | Equality + range queries on most scalar types |
| GIN | `jsonb`/array containment (`@>`, `?`, `@@`), full-text search |
| GiST | Geometric/range types, nearest-neighbour |
| BRIN | Tables where column values are naturally correlated with physical insertion order (e.g. `created_at` on an append-mostly events table). Tiny size, coarse-grained. **Staleness caveat:** BRIN stores MIN/MAX per block range. Dead-tuple removal from VACUUM can cause stale summaries (false-positive block scans) if rows are deleted and the table is not strictly append-only. Enable `autosummarize = on` in the index options (`WITH (autosummarize = on)`) or run `brin_summarize_new_values('idx_name')` periodically. |
| Hash | Equality-only on very high-cardinality columns; rarely worth it over B-tree. |

```sql
-- GIN for jsonb containment (section 3 covers EF Core setup)
CREATE INDEX idx_products_metadata_gin ON catalog.products USING GIN (metadata);

-- BRIN for a large time-series table (cheap, tiny footprint)
CREATE INDEX idx_events_created_brin ON telemetry.events USING BRIN (created_at);
```

### Composite index column order

Put **equality-predicate columns first**, then range columns:

```sql
-- Query: WHERE tenant_id = @t AND inserted_at > @since
-- GOOD: equality first, range second
CREATE INDEX idx_orders_tenant_inserted
    ON orders.orders (tenant_id, inserted_at DESC);

-- BAD: range first — can't skip directly to a tenant
CREATE INDEX idx_orders_inserted_tenant
    ON orders.orders (inserted_at DESC, tenant_id);
```

For covering indexes, use `INCLUDE` to add non-key payload columns (avoids heap fetch):

```sql
CREATE INDEX idx_users_email_covering
    ON auth.users (email)
    INCLUDE (id, display_name);
```

### CREATE / DROP CONCURRENTLY (production rule)

Never lock a live table. Use `CONCURRENTLY` for all production DDL:

```sql
-- Create without blocking writes
CREATE INDEX CONCURRENTLY IF NOT EXISTS idx_orders_status
    ON orders.orders (status)
    WHERE status = 'pending';

-- Drop without blocking writes
DROP INDEX CONCURRENTLY IF EXISTS idx_orders_status;
```

**Caveat:** `CREATE INDEX CONCURRENTLY` and `DROP INDEX CONCURRENTLY` cannot run inside an explicit transaction block. If the operation is interrupted, it may leave an **invalid** index (see validation below).

### Validating with EXPLAIN (ANALYZE, BUFFERS)

Run after every index addition. Read the plan output:

- **Index Scan** — good for high-selectivity (few rows returned).
- **Bitmap Index Scan + Bitmap Heap Scan** — good for moderate selectivity; batches heap access.
- **Seq Scan** — expected when most rows are returned; unexpected means the planner doesn't trust or can't use the index.

```sql
EXPLAIN (ANALYZE, BUFFERS)
SELECT id, status
FROM orders.orders
WHERE tenant_id = '...' AND status = 'pending';
```

Force index use on small datasets for validation only:

```sql
SET enable_seqscan = off;
EXPLAIN (ANALYZE, BUFFERS) SELECT ...;
SET enable_seqscan = on;   -- always re-enable
```

Validate that the new index is not invalid after concurrent creation:

```sql
SELECT c.relname AS index_name, i.indisvalid
FROM pg_class c
JOIN pg_index i ON i.indexrelid = c.oid
WHERE i.indisvalid = false;
```

### Monitoring unused indexes

Query `pg_stat_user_indexes` (or `pg_stat_all_indexes`) after at least a month of production traffic:

```sql
SELECT
    schemaname,
    relname        AS table_name,
    indexrelname   AS index_name,
    idx_scan       AS scans,
    pg_size_pretty(pg_relation_size(indexrelid)) AS size
FROM pg_stat_user_indexes
WHERE idx_scan = 0
ORDER BY pg_relation_size(indexrelid) DESC;
```

Before dropping any zero-scan index, check when statistics were last reset:

```sql
SELECT stats_reset, age(now(), stats_reset)
FROM pg_stat_database
WHERE datname = current_database();
```

### Index bloat and REINDEX CONCURRENTLY

B-tree indexes accumulate bloat from updates and deletes. `VACUUM` does not rebalance B-tree pages.

```sql
-- Rebuild a bloated or invalid index without locking writes
REINDEX INDEX CONCURRENTLY idx_orders_status;
```

If `CREATE INDEX CONCURRENTLY` was interrupted, temporary `_ccnew` / `_ccold` artifacts remain:

```sql
-- Drop the stale new-index attempt, then retry
DROP INDEX CONCURRENTLY IF EXISTS idx_orders_status_ccnew;
REINDEX INDEX CONCURRENTLY idx_orders_status;
```

### Maintenance: ANALYZE and autovacuum

After dropping an index or making large batch writes, refresh planner statistics:

```sql
ANALYZE orders.orders;           -- lightweight; statistics only
VACUUM (ANALYZE) orders.orders;  -- reclaims dead tuples + updates stats
```

Autovacuum normally handles this, but tune `autovacuum_vacuum_scale_factor` and `autovacuum_analyze_scale_factor` downward on high-churn tables.

**Tip:** Upgrade to PostgreSQL 14+ for B-tree deduplication, which reduces bloat buildup on high-write indexes automatically.

### Partitioned-table indexing

`CREATE INDEX CONCURRENTLY` cannot run directly on a partitioned table — use the
official three-step sequence: create a non-concurrent (invalid) index on the parent
with `ON ONLY`, then `CONCURRENTLY` on each child partition, then `ATTACH PARTITION`
to link each child index to the parent (marking it valid once all children are
attached):

```sql
-- Step 1: create the parent index as "invalid" (no data scanned, instant)
CREATE INDEX IF NOT EXISTS idx_events_created
    ON ONLY telemetry.events (created_at);

-- Step 2: create each child-partition index concurrently (no table lock)
CREATE INDEX CONCURRENTLY IF NOT EXISTS idx_events_2024_created
    ON telemetry.events_2024 (created_at);

-- Step 3: attach the child index to the parent (parent becomes valid
--         once all child indexes are attached)
ALTER INDEX idx_events_created
    ATTACH PARTITION idx_events_2024_created;
```

`ALTER INDEX ... ATTACH PARTITION` is the PostgreSQL-recommended pattern — it is
NOT prohibited. Each child-partition index created this way remains an independent
object and can still be dropped individually if needed.

---



### EntityFrameworkCore.Exceptions.PostgreSQL

Turns generic `DbUpdateException` into typed exceptions — no more inspecting inner exceptions.

```bash
dotnet add package EntityFrameworkCore.Exceptions.PostgreSQL
```

```csharp
// In AddDbContext registration
builder.Services.AddDbContext<AppDbContext>(options =>
    options
        .UseNpgsql(connectionString)
        .UseExceptionProcessor());  // enables typed exceptions
```

Catch typed exceptions in handlers:

```csharp
using EntityFramework.Exceptions.Common;

try
{
    await dbContext.SaveChangesAsync();
}
catch (UniqueConstraintException ex)
{
    // ex.ConstraintName, ex.ConstraintProperties available
    throw new ConflictException($"Duplicate value on {ex.ConstraintName}");
}
catch (CannotInsertNullException ex)
{
    throw new ValidationException($"Required field missing: {ex.ConstraintName}");
}
```

Available typed exceptions: `UniqueConstraintException`, `CannotInsertNullException`, `MaxLengthExceededException`, `NumericOverflowException`, `ReferenceConstraintException`.

### EFCore.NamingConventions

Applies snake_case naming globally — no manual `HasColumnName()` per property.

```bash
dotnet add package EFCore.NamingConventions
```

```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options
        .UseNpgsql(connectionString)
        .UseSnakeCaseNamingConvention()); // PascalCase → snake_case automatically
```

Result: `EmailAddress` → `email_address`, `CreatedAt` → `created_at`. Applies to tables, columns, keys, and indexes. Eliminate all `HasColumnName()` / `ToTable()` calls for standard entities.
