# Concurrency & Isolation — EF Core Decision Framework

Provider-neutral framework for choosing the right concurrency strategy.
Engine-specific isolation behavior (e.g., PostgreSQL SSI, Oracle locking) lives in
`dotnet-postgres` / `dotnet-oracle`. This file is the canonical reference for the
concurrency decision tree; both skills cross-link here.

## Default baseline

`READ COMMITTED` is the default for most engines and is sufficient for the vast
majority of use cases. Do NOT raise the isolation level without a concrete anomaly
that lower levels can't prevent.

---

## Decision tree

```
Single-row invariant?
│
├─ YES → Atomic conditional UPDATE (no high isolation needed)
│         • ExecuteUpdateAsync with conditional Where + check rows affected
│         • OR SELECT ... FOR UPDATE (via raw SQL / Dapper)
│
└─ NO (multi-row / write-skew invariant)
      └─ SERIALIZABLE + retry on serialization failure
```

---

## 1. Single-row invariant — atomic conditional UPDATE

When the invariant lives in one row (e.g., "only decrement stock when stock > 0"),
an atomic conditional `UPDATE` is all you need. No elevated isolation required.

```csharp
// Decrement inventory only when sufficient stock exists.
// Returns 1 if the update happened, 0 if the condition was not met.
int affected = await _context.Inventory
    .Where(i => i.ProductId == productId && i.Quantity >= requestedQty)
    .ExecuteUpdateAsync(
        s => s.SetProperty(i => i.Quantity, i => i.Quantity - requestedQty),
        ct);

if (affected == 0)
    // Insufficient stock is an EXPECTED domain failure — return Result.Failure,
    // never throw. Throwing here would violate the Result contract enforced
    // across all skills (see dotnet-domain/references/errors-and-result.md).
    return Result.Failure(InventoryErrors.InsufficientStock);
```

The database engine serializes concurrent attempts on that row automatically.
No explicit transaction or elevated isolation level needed.

---

## 2. Multi-row / write-skew invariant — SERIALIZABLE + retry

When the invariant spans multiple rows or tables (e.g., "total allocated capacity
must not exceed contract limit"), a single conditional UPDATE is not enough.
Use `SERIALIZABLE` so the engine detects conflicting concurrent transactions and
aborts one of them with a serialization failure.

```csharp
const int MaxRetries = 3;

for (int attempt = 0; attempt < MaxRetries; attempt++)
{
    await using var tx = await _context.Database
        .BeginTransactionAsync(IsolationLevel.Serializable, ct);
    try
    {
        // Read phase — all reads participate in the serializable snapshot.
        var totalAllocated = await _context.Allocations
            .Where(a => a.ContractId == contractId)
            .SumAsync(a => a.Amount, ct);

        if (totalAllocated + requested > contract.Limit)
            // Contract limit exceeded is an EXPECTED domain failure — return Result.Failure,
            // never throw. Throwing here would violate the Result contract enforced
            // across all skills (see dotnet-domain/references/errors-and-result.md).
            return Result.Failure(AllocationErrors.ContractLimitExceeded);

        _context.Allocations.Add(new Allocation(contractId, requested));
        await _context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Result.Success(); // success
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure)
    {
        await tx.RollbackAsync(ct);
        if (attempt == MaxRetries - 1) throw;
        // back-off before retry (optional: exponential)
    }
}
```

> **Note:** `SERIALIZABLE` on PostgreSQL uses Serializable Snapshot Isolation (SSI) —
> low-locking but with serialization failures instead of blocking. On SQL Server it
> uses range locks. Behavior differs; see the provider skill for details.

---

## 3. Mixing ExecuteUpdate/Delete with SaveChanges

`ExecuteUpdateAsync` / `ExecuteDeleteAsync` bypass the change tracker and execute
immediately in their own implicit transaction — **unless** an ambient EF transaction
(`BeginTransactionAsync`) is already open, in which case they enlist in it and do NOT
auto-commit. If a subsequent `SaveChangesAsync` fails and no explicit transaction
wraps both calls, the bulk op is NOT rolled back.

Always wrap both in an explicit transaction when they must be atomic:

```csharp
await using var tx = await _context.Database.BeginTransactionAsync(ct);
try
{
    await _context.Items
        .Where(i => i.ExpiresAt < DateTime.UtcNow)
        .ExecuteDeleteAsync(ct);

    _context.AuditLog.Add(new AuditEntry("bulk-expire", DateTime.UtcNow));
    await _context.SaveChangesAsync(ct);
    await tx.CommitAsync(ct);
}
catch
{
    await tx.RollbackAsync(ct);
    throw;
}
```

---

## Raising isolation via explicit transaction

`SaveChangesAsync` alone NEVER raises the isolation level. Always use
`BeginTransactionAsync(IsolationLevel.X)` before the work:

```csharp
await using var tx = await _context.Database
    .BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
// ... reads and writes ...
await tx.CommitAsync(ct);
```

---

## Quick reference

| Scenario | Strategy | Isolation level |
|---|---|---|
| Decrement / conditional single-row update | Atomic conditional `ExecuteUpdateAsync` + check rows affected | READ COMMITTED (default) |
| SELECT FOR UPDATE equivalent | Raw SQL via `FromSql` / Dapper | READ COMMITTED |
| Multi-row write-skew | SERIALIZABLE + retry loop | SERIALIZABLE |
| Bulk op + SaveChanges must be atomic | Explicit `BeginTransactionAsync` | READ COMMITTED (default) |
| Invariant needs repeatable reads within one tx | Explicit `BeginTransactionAsync(RepeatableRead)` | REPEATABLE READ |

---

## Cross-references

- Provider-specific isolation behavior → [dotnet-postgres](../../dotnet-postgres/SKILL.md), [dotnet-oracle](../../dotnet-oracle/SKILL.md)
- Bulk mutations → [ef-performance.md](ef-performance.md)
- Dapper for read-side queries under locking hints → [dotnet-dapper](../../dotnet-dapper/SKILL.md)
