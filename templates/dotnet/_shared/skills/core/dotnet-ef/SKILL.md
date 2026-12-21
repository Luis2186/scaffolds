---
name: dotnet-ef
description: "Trigger: EF Core, DbContext, AsNoTracking, migration, SaveChanges, interceptor, bulk update, named query filter, OwnsOne, view, isolation, concurrency. Provider-agnostic EF Core patterns for writes and selective reads."
license: MIT
metadata:
  author: scaffolds
  version: "1.1"
---

## Activation Contract

- Configuring or registering a module's `DbContext` (any provider).
- Writing `IEntityTypeConfiguration<T>` for entity mapping, indexes, or constraints.
- Choosing EF Core vs Dapper for a given query or mutation.
- Using `ExecuteUpdateAsync`/`ExecuteDeleteAsync` for bulk mutations.
- Wiring SaveChanges interceptors (audit, soft-delete, outbox).
- Parallel read scenarios requiring `IDbContextFactory`.
- Hot-path queries needing compiled queries (`EF.CompileAsyncQuery`).

## Hard Rules

- EF Core is the **WRITE side** (change tracking, Unit of Work). Read-heavy queries → prefer Dapper (see [dotnet-dapper](../dotnet-dapper/SKILL.md)). Do NOT mix the two in one handler.
- One `DbContext` per module (schema-per-module). NEVER reference another module's `DbContext`.
- EF reads MUST use `AsNoTracking()` (or `AsNoTrackingWithIdentityResolution` for graphs). Change-tracking on read paths is waste.
- `SaveChangesAsync` is the Unit-of-Work boundary — one logical transaction per command.
- `IDbContextFactory` for parallel/concurrent contexts (`DbContext` is NOT thread-safe).
- Bulk mutations via `ExecuteUpdateAsync`/`ExecuteDeleteAsync` — NEVER load-then-loop for mass updates.
- Multiple collection `Include`s → `AsSplitQuery()` to avoid cartesian explosion.
- Cross-cutting persistence (audit, soft-delete, outbox) via `SaveChangesInterceptor` — NEVER scattered across handlers.
- Hot-path reads → compiled queries (`EF.CompileAsyncQuery`).
- PROVIDER-AGNOSTIC ONLY. Column types, RAW(16)/VARCHAR2/JSONB, provider-specific indexes live in [dotnet-oracle](../dotnet-oracle/SKILL.md) / [dotnet-postgres](../dotnet-postgres/SKILL.md). This skill NEVER names a provider.
- `FromSql` must use interpolated or parameterized form — NEVER string concatenation.
- **Named Query Filters (EF Core 10+):** use `HasQueryFilter("Name", e => pred)` to stack multiple global filters (soft-delete, tenant, etc.) on one entity. Old single-arg `HasQueryFilter` is silently replaced on a second call — always use named form for new code. Bypass selectively with `IgnoreQueryFilters(["Name"])`.
- **Bulk ops + SaveChanges atomicity:** `ExecuteUpdateAsync`/`ExecuteDeleteAsync` bypass change tracking and execute immediately in their own implicit transaction — unless an ambient EF transaction is already open, in which case they enlist in it. Either way, a failed `SaveChangesAsync` after a successful bulk op leaves partial state when no explicit transaction wraps both. Wrap BOTH in `BeginTransactionAsync` when they must be atomic.
- **Do NOT wrap DbContext in a custom `IUnitOfWork`:** `DbContext` already IS the Unit of Work — `SaveChanges` is the commit. An `IUnitOfWork` wrapper adds indirection with zero value; implement the interface directly on `DbContext` if callers need the abstraction.
- **Isolation gate:** `SaveChangesAsync` alone NEVER raises the isolation level. When an invariant needs a stronger level, open an explicit transaction with `BeginTransactionAsync(IsolationLevel.X)` before the work.

## Decision Gates

| Need | Action |
|---|---|
| New entity configuration | `IEntityTypeConfiguration<T>` in `Infrastructure/Persistence/EntityConfigurations/`. |
| Read-only EF query | `AsNoTracking().Select(...)` projecting to DTO; or delegate to Dapper for reporting → [dotnet-dapper](../dotnet-dapper/SKILL.md). |
| Parallel reads | `IDbContextFactory<TContext>` — create a separate context per concurrent branch. |
| Bulk update / delete | `ExecuteUpdateAsync` / `ExecuteDeleteAsync` — no entity load needed. |
| Cross-cutting concern (audit, soft-delete, outbox) | `SaveChangesInterceptor` registered once in the module's DI setup. |
| Provider-specific column type / index | Delegate to [dotnet-oracle](../dotnet-oracle/SKILL.md) or [dotnet-postgres](../dotnet-postgres/SKILL.md). |
| Hot path read (called thousands of times/sec) | Compiled query via `EF.CompileAsyncQuery`. |
| Multiple global filters on one entity | Named query filters — `HasQueryFilter("Name", pred)` (references/named-query-filters.md). |
| Mass update/delete that must be atomic with other writes | Explicit transaction wrapping `ExecuteUpdate/Delete` + `SaveChanges` (references/concurrency.md). |
| Read from a SQL view / call a stored proc or DB function | Keyless entity `HasNoKey().ToView(...)`, `FromSql`, or `HasDbFunction` (references/views-and-functions.md). |
| Map a value object onto column group(s) | `OwnsOne`/`OwnsMany` (references/value-objects-mapping.md). |
| Concurrency: protect an invariant under contention | See references/concurrency.md for the decision tree (atomic conditional UPDATE vs SERIALIZABLE + retry). |

## Execution Steps

1. For a new `DbContext`: derive from `DbContext`, inject `DbContextOptions<T>`, configure default schema in `OnModelCreating`. Call `ApplyConfigurationsFromAssembly` — no inline `.HasColumnType` in `OnModelCreating`.
2. For entity config: write `IEntityTypeConfiguration<T>`, declare strongly-typed ID conversion, set table/schema, add indexes. Provider-specific column types go in the provider skill.
3. For commands: inject `TContext` directly; call aggregate factory/behavior; persist via `SaveChangesAsync(ct)`; return the aggregate ID.
4. For EF reads: `AsNoTracking()` + `.Select(...)` projecting only required columns. If the query is complex (CTEs, window functions), move it to Dapper via [dotnet-dapper](../dotnet-dapper/SKILL.md).
5. For bulk mutations: use `ExecuteUpdateAsync`/`ExecuteDeleteAsync` on the `IQueryable` — no entity hydration.
6. For parallel reads: resolve `IDbContextFactory`, create one context per concurrent branch with `CreateDbContextAsync`, await all branches.
7. For cross-cutting: implement `SaveChangesInterceptor`, override `SavingChangesAsync`; register in `AddDbContext(o => o.AddInterceptors(...))`.

## Output Contract

- `XxxDbContext.cs` with `ApplyConfigurationsFromAssembly` and schema default.
- `EntityConfiguration` files in `Infrastructure/Persistence/EntityConfigurations/`.
- No provider-specific column types or syntax in this layer.
- Bulk mutations via `ExecuteUpdate/Delete`, never load-then-loop.
- Interceptors registered once; no audit/soft-delete logic in handlers.

## References

- [EF Core performance patterns](references/ef-performance.md) — AsNoTracking, AsSplitQuery, IDbContextFactory, ExecuteUpdate/Delete, compiled queries.
- [Named query filters](references/named-query-filters.md) — EF Core 10 multi-filter API, selective bypass with `IgnoreQueryFilters(["Name"])`.
- [Concurrency & isolation](references/concurrency.md) — decision tree: atomic conditional UPDATE vs SERIALIZABLE + retry; mixing bulk ops with SaveChanges.
- [Views, stored procs & DB functions](references/views-and-functions.md) — keyless entities, `FromSql`, `HasDbFunction` for TVFs and scalars.
- [Value object mapping](references/value-objects-mapping.md) — `OwnsOne`/`OwnsMany` for domain value objects; column-group mapping.
- Raw SQL / Dapper read side: [dotnet-dapper](../dotnet-dapper/SKILL.md)
- Oracle provider specifics: [dotnet-oracle](../dotnet-oracle/SKILL.md)
- PostgreSQL provider specifics: [dotnet-postgres](../dotnet-postgres/SKILL.md)
- Domain value object modeling: [dotnet-domain](../dotnet-domain/SKILL.md)
- CQRS handler contract: [vsa-cqrs](../vsa-cqrs/SKILL.md)
