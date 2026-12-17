# Engine-Agnostic Query Patterns

Concrete read-side patterns that stay portable across DB engines. Engine-specific
syntax/tuning belongs in the adapter skill (`dotnet-oracle`, `dotnet-postgres`), not here.

## 1. Keyset (seek) pagination — preferred for large sets

Avoid `OFFSET N` on large tables (the engine still scans the skipped rows). Seek by
the last-seen unique key instead. Always order by a unique, stable column.

```sql
-- First page
SELECT id, name, created_at
FROM   product
ORDER  BY created_at DESC, id DESC
FETCH FIRST @PageSize ROWS ONLY;   -- ANSI SQL:2008; map to engine equivalent in the adapter

-- Next page (cursor = last row's created_at + id)
SELECT id, name, created_at
FROM   product
WHERE  (created_at, id) < (@LastCreatedAt, @LastId)
ORDER  BY created_at DESC, id DESC
FETCH FIRST @PageSize ROWS ONLY;
```

> `FETCH FIRST ... ROWS ONLY` is ANSI-standard. If a target engine lacks it, that
> mapping is the adapter skill's job — dotnet-dapper stays standard.
>
> **Portability note — row-value constructor:** `(col1, col2) < (@p1, @p2)` is valid
> on PostgreSQL and MySQL but **NOT supported by SQL Server** (T-SQL does not implement
> row-value predicates). For SQL Server targets, the adapter skill must expand this to:
> ```sql
> WHERE created_at < @LastCreatedAt
>    OR (created_at = @LastCreatedAt AND id < @LastId)
> ```

## 2. Offset pagination — only for small/admin lists

```sql
SELECT id, name
FROM   category
ORDER  BY name ASC
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
```

Always clamp `@Take` to a server-side max (e.g. 100). Never trust a client page size.

## 3. Dynamic filters — parameterized whitelist

Never build SQL from user strings. Whitelist the columns that may be filtered, and
bind every value as a parameter.

```csharp
// allowed filter columns — the ONLY identifiers that can reach the SQL text
private static readonly HashSet<string> Filterable = new(StringComparer.OrdinalIgnoreCase)
{
    "status", "category_id"
};

var where = new List<string>();
var p = new DynamicParameters();

foreach (var (col, value) in request.Filters)
{
    if (!Filterable.Contains(col)) continue;          // reject unknown columns
    where.Add($"{col} = @{col}");                      // identifier from whitelist only
    p.Add(col, value);                                 // value ALWAYS a parameter
}

var sql = $"SELECT id, name, status FROM product"
        + (where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : string.Empty)
        + " ORDER BY id DESC FETCH FIRST @PageSize ROWS ONLY";
p.Add("PageSize", Math.Min(request.PageSize, 100));
```

## 4. Dapper multi-mapping — explicit projection

```csharp
// IMPORTANT: always give each entity's ID a UNIQUE alias in the SELECT list,
// then reference that alias in splitOn. Using splitOn: "id" when multiple
// entities share an "id" column causes silent mis-mapping if column order ever
// changes. Unique aliases make the split unambiguous and column-order-safe.
const string sql = """
    SELECT o.id   AS OrderId,   o.placed_at,
           l.id   AS LineId,    l.sku, l.quantity
    FROM   "order" o
    JOIN   order_line l ON l.order_id = o.id
    WHERE  o.id = @OrderId
    ORDER  BY l.id;
    """;

var lookup = new Dictionary<Guid, OrderResponse>();
await connection.QueryAsync<OrderRow, OrderLineRow, OrderResponse>(
    sql,
    (o, l) =>
    {
        if (!lookup.TryGetValue(o.Id, out var order))
        {
            order = new OrderResponse(o.Id, o.PlacedAt, new List<OrderLineResponse>());
            lookup.Add(o.Id, order);
        }
        order.Lines.Add(new OrderLineResponse(l.Id, l.Sku, l.Quantity));
        return order;
    },
    new { OrderId = orderId },
    splitOn: "LineId");
```

## 5. Full query handler shape — single row + Result

The handler is `internal sealed`, returns `Result<T>`, and NotFound is a failure,
never a throw (consistent with vsa-cqrs).

```csharp
internal sealed class GetCompanyQueryHandler(IDbConnectionFactory factory)
    : IQueryHandler<GetCompanyQuery, CompanyResponse>
{
    public async Task<Result<CompanyResponse>> Handle(GetCompanyQuery query, CancellationToken ct)
    {
        using var connection = factory.CreateConnection();

        const string sql = """
            SELECT c.id, c.name, c.rut, c.is_active
            FROM   company c
            WHERE  c.id = @CompanyId AND c.deleted_at IS NULL
            """;

        // Pass the CancellationToken via CommandDefinition — it is the only
        // way to honour request cancellation in Dapper's async API.
        var company = await connection.QuerySingleOrDefaultAsync<CompanyResponse>(
            new CommandDefinition(sql, new { query.CompanyId }, cancellationToken: ct));

        return company is not null
            ? company
            : Result.Failure<CompanyResponse>(CompanyErrors.NotFound);
    }
}
```

## 6. Count + page data in a SINGLE round-trip (paginated list)

> **When to use OFFSET vs keyset:** This example uses `OFFSET` intentionally — it is
> appropriate for small administrative lists where total-row counts are bounded and
> page jumps by number are required. For large or unbounded tables, use the keyset
> pattern from §1 (no OFFSET, no full-table scan of skipped rows). Using OFFSET on
> large tables causes O(N) scans — the engine must count N rows before returning any.

Return the total count and the page rows in one DB call with `QueryMultipleAsync`.
The `WHERE` is assembled only from server-controlled condition strings; every value
is a bound parameter (see the whitelist rule in §3).

```csharp
public async Task<Result<PagedResponse<CompanyResponse>>> Handle(
    ListCompaniesQuery query, CancellationToken ct)
{
    using var connection = factory.CreateConnection();

    var conditions = new List<string> { "c.deleted_at IS NULL" };
    var p = new DynamicParameters();

    if (query.IsActive.HasValue)
    {
        conditions.Add("c.is_active = @IsActive");
        p.Add("IsActive", query.IsActive.Value);
    }
    // Case-insensitive text search is engine dialect (ILIKE / citext / UPPER):
    // keep it in the adapter — see dotnet-postgres / dotnet-oracle.

    var where = string.Join(" AND ", conditions);
    p.Add("Offset", (query.Page - 1) * query.PageSize);
    p.Add("PageSize", Math.Min(query.PageSize, 100));

    var sql = $"""
        SELECT COUNT(*) FROM company c WHERE {where};

        SELECT c.id, c.name, c.rut, c.is_active
        FROM   company c
        WHERE  {where}
        ORDER  BY c.name
        OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
        """;

    using var multi = await connection.QueryMultipleAsync(
        new CommandDefinition(sql, p, cancellationToken: ct));
    var total = await multi.ReadSingleAsync<int>();
    var items = (await multi.ReadAsync<CompanyResponse>()).ToList();

    return new PagedResponse<CompanyResponse>(items, query.Page, query.PageSize, total);
}
```

## 7. JOIN conventions

Choose the JOIN type based on which side(s) are optional.

| JOIN type | When to use |
|-----------|-------------|
| `INNER JOIN` | Both sides are required. Rows without a match on either side are excluded. |
| `LEFT JOIN` | Left side is required; right side is optional. Rows with no right-side match appear with NULLs. |
| `FULL JOIN` | Either side may be absent. All rows from both tables appear; unmatched side is NULL. |
| `SELF JOIN` | Compare rows within the same table (e.g., shallow manager/employee hierarchy). Use with explicit aliases (`e1`, `e2`). |
| `CROSS JOIN` | Cartesian product — every left row × every right row. Rarely needed in read handlers; use deliberately. |
| `RIGHT JOIN` | **Banned.** Rewrite as a `LEFT JOIN` with the operands swapped — semantically identical, easier to read. |

> `WITH RECURSIVE` (for deep hierarchies) is engine-specific — use the adapter skill (`dotnet-oracle`, `dotnet-postgres`), not here.

```sql
-- RIGHT JOIN (banned)
SELECT e.name, d.name
FROM   departments d
RIGHT JOIN employees e ON e.department_id = d.id;

-- Equivalent LEFT JOIN (preferred)
SELECT e.name, d.name
FROM   employees e
LEFT JOIN departments d ON e.department_id = d.id;
```

## 8. UNION vs UNION ALL

`UNION` deduplicates the combined result set (sort + hash dedup pass). `UNION ALL` concatenates without dedup.

**Default to `UNION ALL`** when you know the sets are disjoint — it avoids the extra sort/dedup cost.

```sql
-- Disjoint sets — use UNION ALL
SELECT id, name FROM active_product
UNION ALL
SELECT id, name FROM archived_product;

-- Overlapping sets where dedup is required — use UNION
SELECT customer_id FROM order_table
UNION
SELECT customer_id FROM quote_table;
```

Rules:
- Column count and compatible types must match across all `SELECT` legs.
- A single `ORDER BY` goes at the end of the last `SELECT` and sorts the entire result.
- `UNION` (with dedup) is only worth the cost when duplicate rows would be semantically incorrect.

## 9. Atomic conditional UPDATE (single-row concurrency)

For single-row invariants guarded by a condition (e.g. "only decrement stock if stock > 0"), a single atomic `UPDATE` is safer and cheaper than a read-then-write pattern.

```csharp
// Dapper: atomic conditional UPDATE — returns the number of affected rows
const string sql = """
    UPDATE inventory
    SET    stock = stock - @Amount
    WHERE  product_id = @ProductId
      AND  stock >= @Amount
    """;

int affected = await connection.ExecuteAsync(sql, new { ProductId = id, Amount = amount });

if (affected == 0)
    return Result.Failure(InventoryErrors.InsufficientStock);
```

Why this works:
- The `WHERE` guard and the mutation execute atomically in a single statement — no race window.
- `ExecuteAsync` returns the row count; 0 means the guard condition was false.
- No explicit transaction needed for a single-row guard.

**Pessimistic alternative:** `SELECT … FOR UPDATE` locks the row before the update; engine-specific — use the adapter skill.

**Multi-row or cross-entity invariants:** those require a proper optimistic/pessimistic concurrency strategy. See [dotnet-ef/references/concurrency.md](../../dotnet-ef/references/concurrency.md) for the decision framework (do NOT duplicate it here).

## 10. Index caveat — OR predicate

A `WHERE` clause that ORs two different indexed columns defeats both indexes on most engines, forcing a full table scan:

```sql
-- BAD: even if both columns are individually indexed, neither index can be used
SELECT id, name FROM employee
WHERE  name = @Name OR job_title = @JobTitle;

-- GOOD: each leg uses its own index; results are combined without dedup overhead
SELECT id, name FROM employee WHERE name = @Name
UNION ALL
SELECT id, name FROM employee WHERE job_title = @JobTitle;
```

Add this to your pre-flight checklist whenever a query uses `OR` across non-composite-indexed columns.

## Checklist

- [ ] No `SELECT *` — explicit columns mapped to a DTO.
- [ ] Every value is a bound parameter; identifiers come only from a whitelist.
- [ ] Stable `ORDER BY` on a unique key before any pagination.
- [ ] Page size clamped to a server-side maximum.
- [ ] No engine-specific syntax — portable SQL only.
- [ ] Returns `Result<T>`; NotFound is a failure, not a throw.
- [ ] No `RIGHT JOIN` — rewrite as `LEFT JOIN` with swapped operands.
- [ ] `OR` across two indexed columns → rewrite as `UNION ALL`.
- [ ] `UNION ALL` for disjoint sets; `UNION` only when dedup is required.
- [ ] Single-row concurrency guard → atomic conditional `UPDATE` + rows-affected check.
