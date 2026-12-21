---
name: dotnet-postgres
description: "Trigger: PostgreSQL, Postgres, Npgsql, JSONB, ILIKE, partial index, CTE, citext, isolation level, serialization 40001, snake_case, EXPLAIN, GIN, BRIN. PostgreSQL-specific EF Core and Dapper conventions for .NET."
license: MIT
metadata:
  author: scaffolds
  version: "1.2"
---

## Activation Contract

- Registering a module's `DbContext` with `UseNpgsql`.
- Writing `IEntityTypeConfiguration<T>` with PostgreSQL-specific column types (`jsonb`, `citext`, `uuid`, `timestamptz`).
- Implementing case-insensitive search (ILIKE / citext).
- Adding partial indexes, GIN indexes, or expression indexes for PostgreSQL.
- Writing complex read queries (CTEs, window functions, `DATE_TRUNC`, `ROW_NUMBER`) via Dapper.
- Setting up Testcontainers for PostgreSQL integration tests.
- Diagnosing slow queries with `EXPLAIN (ANALYZE, BUFFERS)`.

## Hard Rules

- Provider is Npgsql (`UseNpgsql`). NEVER mix Oracle/SQL Server provider config here.
- Case-insensitive search: use `ILIKE` or a `citext` column. NEVER `LOWER()` on both sides — it kills index use. Prefer a `citext` column or an expression index on `lower(col)`.
- Soft-delete: partial indexes via `HasFilter("deleted_at IS NULL")` — keep index small, queries fast.
- Schemaless / semi-structured data: map to `jsonb`. Add a GIN index when you query into JSON fields.
- Complex reads (CTEs, window functions like `ROW_NUMBER`, `DATE_TRUNC`) go via Dapper raw SQL using [dotnet-dapper](../dotnet-dapper/SKILL.md) patterns. This dialect knowledge lives here, not in dotnet-dapper.
- IDs: prefer `uuid` (app-generated via `Guid.CreateVersion7()` — UUIDv7, time-ordered, avoids B-tree index fragmentation on insert). NEVER `Guid.NewGuid()` (UUIDv4, random) for entity PKs — random PKs fragment B-tree indexes. `gen_random_uuid()` is also UUIDv4; acceptable only when app-side generation is impossible. NEVER sequences for entity PKs.
- Schema-per-module maps directly to PostgreSQL schemas. Set the default schema on the `DbContext`.
- Integration tests: `Testcontainers` `PostgreSqlContainer`, pinned image version (e.g. `postgres:16`). NEVER SQLite in-memory.
- Validate slow query plans with `EXPLAIN (ANALYZE, BUFFERS)` before claiming a query is fast.
- Recommended near-standard packages: `EntityFrameworkCore.Exceptions.PostgreSQL` (turns `DbUpdateException` into typed `UniqueConstraintException` / `CannotInsertNullException`) + `EFCore.NamingConventions` (`UseSnakeCaseNamingConvention()` → snake_case tables/columns automatically).
- PostgreSQL has only 3 real isolation levels: READ COMMITTED (default), REPEATABLE READ, SERIALIZABLE. `READ UNCOMMITTED` silently degrades to READ COMMITTED — NEVER rely on it.
- Under REPEATABLE READ or SERIALIZABLE, transactions can abort with serialization error `SqlState 40001`. You MUST catch it and retry with bounded retries. Plan for this from day one when using those levels.

## Decision Gates

| Need | Action |
|---|---|
| Case-insensitive search | `ILIKE @param` in Dapper, or `citext` column + normal equality. NEVER `LOWER(col) = LOWER(@p)`. |
| Soft-delete index | `HasFilter("deleted_at IS NULL")` in `IEntityTypeConfiguration<T>`. |
| Schemaless / JSON field | Map column as `jsonb`; add `.HasColumnType("jsonb")`; add GIN index via `HasIndex(...).HasMethod("GIN")`. |
| Complex report (aggregation, windowing) | CTE or window-function SQL via Dapper — keep it in this adapter, not in dotnet-dapper. |
| Integration test DB | `PostgreSqlContainer` from Testcontainers, pinned image, apply migrations once per fixture. |
| Slow query diagnosis | Run `EXPLAIN (ANALYZE, BUFFERS)` in psql. Add index or rewrite query based on actual plan. |
| Cross-statement read consistency / reusable shape | Single handler → CTE. Reused across handlers → `CREATE VIEW`. Expensive + stale reads OK → `MATERIALIZED VIEW`. |
| Index not being used | `OR` across two different indexed columns (`a=@x OR b=@y`) uses NEITHER index — rewrite as `UNION ALL` of two indexed scans. Low-cardinality columns rarely benefit from a plain B-tree index. |
| Concurrency control | See framework in [dotnet-ef](../dotnet-ef/SKILL.md) for single-row vs multi-row decision; apply PG-specific isolation and retry patterns from [postgres-patterns](references/postgres-patterns.md). |
| Slow query / missing index | Run `EXPLAIN (ANALYZE, BUFFERS)`; add index with `CREATE INDEX CONCURRENTLY`. Validate with Index Scan in plan output. |
| `jsonb`/array search | GIN index (`USING GIN`). For large append-only time-series, prefer BRIN. See [postgres-patterns §9](references/postgres-patterns.md). |

## Execution Steps

1. Register DbContext: `builder.Services.AddDbContext<TContext>(o => o.UseNpgsql(connStr))`. Set default schema via `modelBuilder.HasDefaultSchema("module_name")`.
2. For `IEntityTypeConfiguration<T>`: declare `uuid` PK with `ValueGeneratedNever()` (app generates). Map `string` JSON fields with `.HasColumnType("jsonb")`. Map `bool` as `boolean` (Npgsql handles it natively). Map timestamps as `timestamptz` (`DateTimeOffset`).
3. For partial indexes: `builder.HasIndex(e => e.Rut).IsUnique().HasFilter("deleted_at IS NULL")`.
4. For GIN indexes on JSONB: add via `migrationBuilder.Sql("CREATE INDEX idx_x_data_gin ON module.table USING GIN (data_col)")`.
5. For case-insensitive text columns: use `citext` — `builder.Property(e => e.Email).HasColumnType("citext")`. No custom converter needed.
6. For complex Dapper reads: write the CTE/window SQL in the handler, open via `IDbConnectionFactory`, parameterize all inputs. See [postgres-patterns](references/postgres-patterns.md).
7. For integration tests: inherit from a shared `PostgreSqlContainerFixture`; apply migrations once; wrap each test in a transaction and roll back.

## Output Contract

- `DbContext` registered with `UseNpgsql` and explicit default schema.
- Entity configurations with explicit PostgreSQL column types where they differ from defaults.
- Partial indexes, GIN indexes, and citext columns in `IEntityTypeConfiguration<T>` or migrations.
- Dapper SQL for CTEs/window functions in the handler, fully parameterized.
- Integration tests using `PostgreSqlContainer` with a pinned image.

## References

- [PostgreSQL patterns](references/postgres-patterns.md) — partial indexes, CTE/window SQL, ILIKE, JSONB GIN index, isolation levels + retry, CTE chained INSERTs, index caveats, recommended packages.
- EF Core write-side patterns: [dotnet-ef](../dotnet-ef/SKILL.md)
- Engine-agnostic read patterns: [dotnet-dapper](../dotnet-dapper/SKILL.md)
- CQRS handler contract: [vsa-cqrs](../vsa-cqrs/SKILL.md)
