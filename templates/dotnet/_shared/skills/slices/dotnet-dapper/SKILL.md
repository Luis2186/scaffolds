---
name: dotnet-dapper
description: "Trigger: query, read side, SQL, Dapper, pagination, projection, dynamic filter, query handler, read model, JOIN, UNION, index, concurrency. Engine-agnostic Dapper / raw-SQL read-side conventions for .NET."
license: MIT
metadata:
  author: scaffolds
  version: "1.1"
---

## Activation Contract

- Writing a read-side Query handler that hits the database directly (Dapper or raw SQL).
- Designing pagination, projection, or dynamic filtering for a query.
- Choosing between ORM projection and raw/Dapper SQL for a read.
- Writing SQL that must stay portable across DB engines (cross-references [vsa-cqrs](../vsa-cqrs/SKILL.md) for the handler contract).

## Hard Rules

- **Read side only.** A query NEVER mutates state. No `INSERT`/`UPDATE`/`DELETE`/`MERGE` in a query handler.
- **Always parameterize.** NEVER concatenate user input into SQL — even for dynamic filters, bind values as parameters. String interpolation into SQL is an injection bug, not a shortcut.
- **Stay ANSI/portable.** NO engine-specific syntax at this layer: no Oracle `ROWNUM`/`RAW(16)`, no PostgreSQL-only casts/CTEs, no T-SQL `TOP`. Engine-specific syntax and tuning live in the adapter skill, NOT here.
- **Project explicit columns.** NEVER `SELECT *`. List the columns and map them to a `sealed record` Response DTO. The DTO is the contract; the table is not.
- **Paginate every list.** Prefer keyset (seek) pagination over `OFFSET` for large sets; `OFFSET` is acceptable only for small/admin lists. ALWAYS `ORDER BY` a stable, unique key — unordered pagination is non-deterministic.
- **Cap result size.** Enforce a max page size server-side. NEVER return an unbounded list.
- **EF Core reads are out of scope — see [dotnet-ef](../dotnet-ef/SKILL.md).** This skill is Dapper / raw SQL only.
- **Reads don't enlist in the write transaction.** Use a dedicated read connection (`IDbConnectionFactory`) for Dapper.
- **Return `Result<T>`.** NotFound is `Result.Failure(...)`, never a thrown exception — consistent with [vsa-cqrs](../vsa-cqrs/SKILL.md).
- **One handler per query**, `internal sealed`, single `Handle` method (same rule as vsa-cqrs).
- **Map naming at the boundary.** Engine/column naming (snake_case, etc.) stays in the query; it never leaks into the domain or the Response contract.
- **OR across two different indexed columns defeats both indexes.** `WHERE a = @x OR b = @y` forces a full scan even when both columns are individually indexed — rewrite as `UNION ALL` of two single-column queries.
- **Prefer `UNION ALL` over `UNION` for disjoint sets.** `UNION` adds a dedup/sort pass; use it only when duplicates are actually possible and must be eliminated.
- **Never use `RIGHT JOIN`.** Rewrite as a `LEFT JOIN` with operands swapped — it is semantically identical and easier to read.

## Decision Gates

| Need | Action |
|---|---|
| Lookup by key | Dapper single-row query; return `Result<TResponse>`. |
| List / search with paging | Keyset pagination + `ORDER BY` unique key; return a paged Response (items + cursor or total). |
| Dynamic filters | Build a parameterized `WHERE` from a **whitelist** of allowed columns; bind every value as a parameter. |
| Complex multi-table read | Dapper with explicit column projection + multi-mapping; keep the SQL ANSI-portable. |
| Engine-specific optimization | STOP — delegate: Oracle → [dotnet-oracle](../dotnet-oracle/SKILL.md); PostgreSQL → [dotnet-postgres](../dotnet-postgres/SKILL.md). Keep it OUT of dotnet-dapper. |
| Heavy aggregation / reporting | Consider a read model / materialized projection; document its refresh strategy. |
| Combine rows from two queries | `UNION ALL` when result sets are disjoint; `UNION` only when dedup is required — see references. |
| Choose a JOIN shape | `INNER` (match required on both sides), `LEFT` (left required, right optional), `FULL` (either side may be absent) — see references. Never `RIGHT JOIN`. |
| Protect a single-row invariant from concurrent raw SQL | Atomic conditional `UPDATE … WHERE <guard>` + check rows-affected from `ExecuteAsync`; see references for the full recipe and [dotnet-ef/references/concurrency.md](../dotnet-ef/references/concurrency.md) for the decision framework. |

## Execution Steps

1. Define `XQuery` (`sealed record`, `IQuery<TResponse>`) and the `XResponse` DTO in the slice (per vsa-cqrs).
2. In `XQueryHandler` (`internal sealed`), open a read connection via `IDbConnectionFactory`.
3. Write ANSI SQL selecting ONLY the DTO columns.
4. Parameterize all inputs; for dynamic filters, append parameterized clauses from the column whitelist.
5. Apply a stable `ORDER BY` + pagination (keyset preferred). Clamp page size to the max.
6. Map rows to `XResponse`; NotFound → `Result.Failure(...)`.
7. If you need engine-specific syntax or tuning, move it into the engine adapter skill and keep dotnet-dapper portable.

## Output Contract

A read-only query handler returning `Result<T>`: fully parameterized, projected to an explicit DTO, paginated with a stable order, and written in engine-agnostic SQL. No `SELECT *`, no string-built SQL, no engine-specific syntax.

## References

- [Engine-agnostic query patterns](references/agnostic-query-patterns.md) — keyset paging, whitelist filters, Dapper multi-mapping.
- Query handler contract & `Result<T>`: [vsa-cqrs](../vsa-cqrs/SKILL.md)
- EF Core write side: [dotnet-ef](../dotnet-ef/SKILL.md)
- Oracle-specific adapter: [dotnet-oracle](../dotnet-oracle/SKILL.md)
- PostgreSQL-specific adapter: [dotnet-postgres](../dotnet-postgres/SKILL.md)
