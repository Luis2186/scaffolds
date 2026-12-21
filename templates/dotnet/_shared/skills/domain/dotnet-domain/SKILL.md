---
name: dotnet-domain
description: "Trigger: domain entity, aggregate root, value object, domain event, strongly typed ID, UUIDv7, smart enum, primitive obsession, DDD tactical pattern. .NET domain layer conventions."
license: MIT
metadata:
  author: scaffolds
  version: "1.1"
---

## Activation Contract

- Creating or modifying a domain entity or aggregate root.
- Defining a value object (`Email`, `Money`, `Address`, etc.).
- Implementing a domain event raised by a state transition.
- Designing aggregate boundaries or strongly-typed IDs.
- Replacing a rules-carrying primitive (`string`/`int`/`decimal`) with a value object (primitive obsession).
- Writing a domain service for cross-aggregate logic.

## Hard Rules

- Domain layer has ZERO external NuGet dependencies. Only references the solution's `SharedKernel` project.
- Aggregate roots derive from `AggregateRoot<TId>` (carries `IDomainEvent` collection). Plain entities derive from `Entity<TId>` (no events). NEVER add events to a non-root entity.
- Entities and aggregate roots are `sealed`. NO inheritance unless an explicit polymorphic domain rule requires it.
- Entities are a `class`, NEVER a `record`. EF Core change tracking relies on REFERENCE identity — a `record`'s value equality silently breaks change tracking and identity resolution. `record` is for value objects, domain events, and DTOs only.
- Entities have PRIVATE constructors + STATIC factory methods. The factory is the ONLY way to create an instance.
- Property setters are `private`. Mutations happen ONLY through named behavior methods on the entity.
- Strongly-typed IDs are `public readonly record struct XId(Guid Value)` with `New()` and `From(Guid)` static factories. NEVER pass `Guid` or `int` as an identifier across method boundaries.
- `XId.New()` generates the value with `Guid.CreateVersion7()` (.NET 9+) — a **time-ordered UUIDv7**, NOT random `Guid.NewGuid()` (v4). Time-ordered keys keep DB B-tree indexes from fragmenting on insert.
- IDs are generated APP-SIDE in the factory method — NEVER by the database. The storage mapping (PostgreSQL `uuid`, Oracle `RAW(16)`, etc.) is the provider skill's concern (`dotnet-postgres` / `dotnet-oracle`); this layer stays provider-agnostic.
- All timestamps are `DateTimeOffset`. NEVER `DateTime`. Entity behavior methods accept `DateTimeOffset now` as a parameter — they MUST NOT call `DateTime.UtcNow` or `DateTimeOffset.UtcNow` internally.
- The handler (Application layer) obtains `now` from injected `TimeProvider` (.NET 8+ built-in abstraction). NEVER create a custom `IDateTimeProvider` / `IClock` interface.
- Value objects are immutable `sealed record` types. Created via `XX.Create(...)` returning `Result<XX>`. The constructor is private. Equality is by value (records give it for free).
- Finite-set types (status, kind, category) are plain `enum` mapped via `EnumToStringConverter` (the mapping lives in the EF/provider layer — see `dotnet-ef`). Smart-enum-like record structs ONLY when the type carries BEHAVIOR (predicates, transitions).
- Domain events are `sealed record` with primary constructor implementing `IDomainEvent`. Raised from inside the entity's behavior method via `RaiseEvent(...)`. NEVER raised from a handler.
- Domain Errors live in a `XErrors` static class per aggregate. Each error has `Code`, `Description`, `Type` matching the `ErrorType` enum from SharedKernel.
- Repositories in Domain are INTERFACES, opt-in. Create one ONLY when a non-trivial query or transaction pattern cannot be expressed cleanly inline with `DbContext`. Default is to use `DbContext` directly from the handler.

## Decision Gates

| Need | Action |
|---|---|
| New aggregate root | `sealed class X : AggregateRoot<XId>`. Static `Create(...)` factory raises domain event. See [aggregates-and-entities](references/aggregates-and-entities.md). |
| Entity inside an aggregate (not the root) | `sealed class Y : Entity<YId>`. NO events. Accessible only through the aggregate root's methods. |
| Single-value VO (`Email`, `Phone`) | `sealed record X { private X(string v); public string Value; public static Result<X> Create(string raw); }`. Map with `ComplexProperty` (NOT `OwnsOne`). See [value-objects](references/value-objects.md). |
| Multi-value VO (`Address`, `Money`) | `sealed record X` with multiple init-only properties + `Create(...)`. Map with `ComplexProperty`; fall back to `OwnsOne` ONLY if `ComplexProperty` does not support the case. |
| Finite-set type (status, kind, criticality) | Plain `enum` + `EnumToStringConverter` + check constraint. NEVER int-backed. |
| Finite-set with behavior (state machine transitions, allowed-pair rules) | `readonly record struct` value object with predicates. NOT `Ardalis.SmartEnum` (external dep). |
| Domain event for a state change | `public sealed record XCreated(XId Id, DateTimeOffset OccurredOn) : IDomainEvent`. Raised from the entity's factory or behavior method. |
| Repository interface | Only when DbContext usage is awkward, or a test seam is genuinely needed. Default = no repository. |
| Cross-aggregate rule | Domain Service in `Domain/Services/`. NEVER inside one of the aggregates. |
| Soft delete | Behavior method (`Deactivate(DateTimeOffset now)`) sets `is_active = false` + `deactivated_at = now`, raises event. NEVER a public `DeletedAt` setter. |

## Execution Steps

1. Decide whether you are creating an aggregate root, an internal entity, a value object, an event, or a domain service per Decision Gates.
2. Create the strongly-typed ID (`record struct XId(Guid Value)`) in `Domain/{Aggregate}/XId.cs`.
3. Write the entity in `Domain/{Aggregate}/X.cs`: private constructor, private setters, static `Create(...)` factory accepting `DateTimeOffset now`, behavior methods raising events.
4. Define associated domain events as `sealed record` in `Domain/{Aggregate}/Events/`.
5. Define `XErrors` static class in `Domain/{Aggregate}/Errors/` for known failure cases.
6. If a repository interface is justified, declare it in `Domain/{Aggregate}/IXRepository.cs`. Otherwise skip — the handler uses `DbContext` directly.

## Output Contract

- Entity / aggregate root with private ctor + static factory + private setters + named behavior methods.
- Strongly-typed ID record struct co-located with the entity.
- Domain events for every observable state change.
- `XErrors` static class.
- EF mapping lives in `Infrastructure/Persistence/EntityConfigurations/` (see `dotnet-ef`) — NOT inside the Domain project.

## References

- [Aggregates and entities](references/aggregates-and-entities.md)
- [Value objects](references/value-objects.md)
- [Domain events](references/domain-events.md)
- [Domain services and repositories](references/domain-services-and-repositories.md)
- [Errors and result pattern](references/errors-and-result.md)
- [Anti-patterns](references/anti-patterns.md)
