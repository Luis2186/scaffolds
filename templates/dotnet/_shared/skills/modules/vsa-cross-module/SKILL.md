---
name: vsa-cross-module
description: "Trigger: cross-module, cross-schema query, transaction across modules, module communication, strong vs eventual consistency, BFF, reporting module. Query and write coordination across schema-per-module boundaries in a Modular Monolith."
license: MIT
metadata:
  author: scaffolds
  version: "1.0"
---

## Activation Contract

- Querying data that lives in more than one module's schema.
- Writing across modules where all parts must succeed or fail together.
- Deciding between eventual and strong consistency for a cross-module operation.
- Adding a Reporting module or a BFF/Composite View that aggregates multiple modules.
- Enforcing that no module reaches into another module's schema.

## Hard Rules

- Modules NEVER query another module's schema or tables directly. NO cross-schema JOINs in application queries.
- Cross-module reads go through the other module's `PublicApi` interface OR via locally-denormalized data kept in sync by integration events. Never reach into internals.
- Default to EVENTUAL consistency (domain event → integration event via Outbox — see [dotnet-messaging](../dotnet-messaging/SKILL.md)). Use STRONG consistency ONLY when a failure in one module MUST fail the whole operation (financial, inventory reservation, booking).
- Strong cross-module consistency works ONLY when all module schemas share the SAME physical database (one shared DbContext transaction via a `TransactionManager`). It does NOT span separate databases — that requires a saga/process manager (see [dotnet-messaging](../dotnet-messaging/SKILL.md)).
- Cross-schema reporting via DB views breaks boundaries at the DB level — allowed ONLY inside a dedicated Reporting module, enforced by architecture tests (see [vsa-architecture](../vsa-architecture/SKILL.md)), with a read-only DB user.
- Integration events flow only through the Outbox; consumers must be idempotent (Inbox). Do NOT re-document mechanics here — see [dotnet-messaging](../dotnet-messaging/SKILL.md).
- A module exposing data does so via a stable, versioned `PublicApi` contract. Never expose internal entities or DbContext types across module boundaries (see [dotnet-ef](../dotnet-ef/SKILL.md) — one DbContext per module).

## Decision Gates

| Scenario | Strategy |
|---|---|
| Combine data from a few modules for one response | Inter-module API calls via `PublicApi` (simplest; watch N+1) |
| Foreign data read often, read-perf critical | Denormalize via integration events (eventual) |
| Reporting / analytics across modules | DB view in a Reporting module (arch-test-enforced boundary exception) |
| Aggregate many modules for a UI | Composite View / BFF (optional YARP gateway) |
| Cross-module write, parts may fail independently | Eventual: local commit + integration event; others react |
| Cross-module write, all-or-nothing required | Strong: `TransactionManager` (shared transaction, SAME database only) |
| Write spans separate databases | Saga / process manager — see [dotnet-messaging](../dotnet-messaging/SKILL.md) |

## Execution Steps

**For cross-module reads:**
1. Identify how many modules own the data and how often it changes.
2. Pick strategy from Decision Gates above.
3. For PublicApi: expose an interface in the source module; inject it in the consuming module's handler.
4. For denormalization: publish an integration event on change; consuming module's handler updates its local read-model copy.
5. For DB views / Reporting module: create the view in a migration, map with `HasNoKey().ToView(...)` in a read-only DbContext, enforce access via architecture tests.

**For cross-module writes:**
1. Determine if a partial failure is acceptable → eventual, else → strong.
2. Eventual: save local aggregate, publish domain event, domain event handler writes integration event to Outbox (same transaction). Other modules react asynchronously.
3. Strong: inject `ITransactionManager`; begin a transaction on the initiating DbContext; call `transactionManager.SetTransaction(transaction)`; each module DbContext joins via `Database.UseTransactionAsync(...GetDbTransaction())` inside `SaveChangesAsync`; commit via `transactionManager.CommitTransactionAsync()`.
4. Add or update architecture tests to enforce module boundary rules. See [vsa-architecture](../vsa-architecture/SKILL.md).

## Output Contract

- PublicApi interface per module that exposes data to other modules.
- Handler that combines data from multiple PublicApi calls (no cross-schema EF queries).
- OR: integration event + local read-model handler for denormalized data.
- OR: DB view migration + read-only entity + `ReadModelsDbContext` (Reporting module only).
- OR: `ITransactionManager` / `TransactionManager` + updated `SaveChangesAsync` override per participating DbContext.
- Architecture tests updated to enforce new boundary rules.

## References

- [Query strategies](references/query-strategies.md) — code for all 5 cross-schema query patterns.
- [Transactions](references/transactions.md) — `ITransactionManager` implementation + strong-vs-eventual decision framework.
- [dotnet-messaging](../dotnet-messaging/SKILL.md) — Outbox / integration events / Inbox (idempotency).
- [vsa-architecture](../vsa-architecture/SKILL.md) — module boundaries + architecture tests.
- [dotnet-ef](../dotnet-ef/SKILL.md) — one DbContext per module; `HasNoKey().ToView(...)`.
