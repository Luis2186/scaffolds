# Anti-Patterns

Consolidated catalogue of domain modeling mistakes the codebase MUST refuse. Each entry pairs the mistake with its cost.

## Anemic domain model

### ❌ Public setters everywhere with no behavior
```csharp
public class Order
{
    public Guid Id { get; set; }
    public string Reference { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; }
}
```
The entity is a data bag. Business rules end up scattered in handlers and services. Invariants drift. The single biggest anti-pattern in .NET DDD projects.

### ❌ Domain logic inside Command Handlers
```csharp
public async Task Handle(UpdateOrderCommand cmd, ...)
{
    var o = await db.Orders.FindAsync(cmd.Id);
    if (o.Status == OrderStatus.Confirmed) return Result.Failure(...);   // domain rule in the handler
    o.Reference = cmd.NewReference;
    o.UpdatedAt = DateTime.UtcNow;
}
```
The rule "confirmed orders cannot be modified" belongs INSIDE `Order.UpdateReference(...)`. The handler orchestrates I/O; the entity enforces rules.

### ❌ Entities without behavior methods, only properties
Entity tests reduce to "did we set the property?". The aggregate is a thin wrapper around the database row. Domain knowledge lives elsewhere.

## Constructors and factories

### ❌ Public constructors on entities and value objects
Any code can create an instance bypassing validation. Use `private` constructors + `static Create(...)` factories.

### ❌ Validation by `throw` inside a value object constructor
```csharp
public Email(string value)
{
    if (!value.Contains('@')) throw new ArgumentException(...);
    Value = value;
}
```
Exceptions force every caller to wrap in `try`/`catch`. Use `Result<T> Create(string raw)` returning a typed error.

### ❌ Mutation via constructor (rebuilding the entity)
```csharp
var renamed = new Order(existing.Id, existing.CustomerId, newReference, ...);
```
That bypasses the entity's invariants. Use the behavior method: `existing.UpdateReference(newReference, now)`.

### ❌ Static factory that does not raise the corresponding domain event
`Order.Create(...)` MUST raise `OrderCreated`. If the create method skips the event, downstream consumers (projections, audit, integration events) never observe the creation.

## Strongly-typed IDs

### ❌ Passing `Guid` or `int` as an identifier across methods
The compiler cannot tell a `CustomerId` from an `OrderId` if both are bare `Guid`. Real bugs result from passing one in place of the other.

### ❌ Generating IDs server-side (DB sequences, IDENTITY)
The aggregate cannot raise events that reference its own ID until after `SaveChangesAsync`. Always client-side via `XId.New()`.

### ❌ `record class` for IDs instead of `readonly record struct`
Allocation cost on every comparison. Use `readonly record struct`.

### ❌ Public mutable property on the ID type
The ID's `Value` is the identity. It must be `init`-only or get-only — never settable.

## Value objects

### ❌ Mutable VOs with `{ get; set; }`
Defeats the entire concept. A VO is identified by its values; if the values change, it's a different VO.

### ❌ Sharing one VO across many entities and mutating it
Mutating a shared instance corrupts other entities. Either make it immutable (correct) or copy on write.

### ❌ `OwnsOne` by default
EF 8+ ships `ComplexProperty` specifically for VOs. Default to it; fall back to `OwnsOne` only with a documented reason.

### ❌ "Primitive obsession" VOs
A `Name` wrapper with no validation and no methods is just `string` with extra syntax. Either give it real validation/behavior or use `string`.

## Smart enums

### ❌ Promoting every `enum` to `Ardalis.SmartEnum`
External dep, more code, more ceremony. For type-only enums (`CustomerKind`, `PaymentMethod`), plain `enum` + `EnumToStringConverter` is correct.

### ❌ Smart-enum-like record structs without behavior
If the type has NO methods, it should be a plain `enum`. The smart-enum pattern earns its keep ONLY when behavior is present.

### ❌ Integer-backed enums for persistence
A column with `0`, `1`, `2` is unreadable in DB dumps and admin queries. Add an enum value and the integers shift. Use string-backed via `EnumToStringConverter`.

## Domain events

### ❌ Events with present/future tense names
`CreateOrder` is a Command. `OrderCreated` is an event. Events describe what HAPPENED.

### ❌ Carrying the full entity in the event
`OrderCreated(OrderId Id, Order TheOrder)` — the entity is mutable; events should be immutable snapshots. Carry IDs and minimal data.

### ❌ Raising events from handlers
The handler orchestrates I/O. The aggregate raises events. Anything else is a leak.

### ❌ Domain events crossing module boundaries
Module B subscribing to module A's domain event creates direct coupling. Use integration events for cross-module reactions.

### ❌ Mutating the source aggregate from a domain event handler
The handler reacts to the event. If it modifies the source aggregate, it forms a write-time feedback loop. Use a separate Command if a reaction needs to write back.

### ❌ Forgetting `ClearDomainEvents()`
Events accumulate across multiple `SaveChangesAsync` calls. The interceptor clears them; if you dispatch manually, remember to.

## Repositories

### ❌ Generic `IRepository<T>` with CRUD methods
A bag of `Add`, `Update`, `Remove`, `GetById` is `DbSet<T>` in disguise. Drop the abstraction.

### ❌ Repository methods returning `IQueryable<T>`
The repository's job is to ENCAPSULATE the query. Leaking `IQueryable<T>` to the caller defeats that.

### ❌ Repository per aggregate "for consistency"
Each repository should answer a specific design question. Empty or trivial repositories pollute the DI graph.

### ❌ Business logic inside the repository
"Validate the system before inserting" — that's the aggregate's `Create(...)`. The repository persists; it does not decide.

## Domain services

### ❌ Domain service that wraps a single aggregate's method
If the logic lives in ONE aggregate, it's a method on the aggregate. A service that just forwards is a placeholder for a missing method.

### ❌ Domain service that does I/O
DB queries, HTTP calls, file access — those belong to the Application or Infrastructure layer.

### ❌ Domain service in the Application layer
"Application service" and "Domain service" name different things in DDD. A Domain service that lives in Application is a misnamed orchestrator.

## Clock and randomness

### ❌ `DateTime.UtcNow` or `DateTimeOffset.UtcNow` inside entities or value objects
The entity's behavior becomes time-dependent — tests flake, time-travel scenarios become impossible. Accept `DateTimeOffset now` as a parameter.

### ❌ Custom `IDateTimeProvider` / `IClock` / `ISystemClock` interfaces
.NET 8+ ships `TimeProvider` as the official abstraction. Use it. Inject in handlers; pass `timeProvider.GetUtcNow()` as a parameter into the aggregate method.

### ❌ `Guid.NewGuid()` inside an entity method
Predictability and testability are compromised. Either pass the new ID from the factory (`XId.New()` once at the factory entry) or accept it as a parameter.

## DateTime vs DateTimeOffset

### ❌ Properties typed as `DateTime`
No timezone information. The convention bans `DateTime` from the Domain (see `dotnet-code-conventions/SKILL.md`). Use `DateTimeOffset`.

### ❌ Mixing `DateTime` and `DateTimeOffset` across layers
Implicit conversions hide timezone bugs that surface at the DB boundary. Pick one — and the project picks `DateTimeOffset`.

## Result and errors

### ❌ Returning `null` to signal "not found"
The caller cannot distinguish "not found" from "error". Use `Result.Failure(XErrors.NotFound(id))`.

### ❌ Throwing domain-specific exception types
`SystemNameTakenException` for an expected business failure. Use `Result.Failure(...)`.

### ❌ `Error.Description` with internal details
Stack traces, raw exception messages, internal IDs leaking to the API consumer. The description is part of the public contract.

### ❌ A global `Errors.cs` static class with all errors
Errors live with the aggregate that produces them. `Sales.Order.NotFound` is in `OrderErrors`, not in a global drawer.

## Repository interface naming

### ❌ `IXRepository.Where(predicate)`
That's `DbSet<X>` with extra syntax. Repository methods encode business concepts, not generic predicates.

### ❌ `IXRepository.GetAll()`
"All" is rarely a business concept. Usually you want "all active in team Y" — that's the method name.

### ❌ `IXRepository.Save()`
`DbContext` is the Unit of Work. `Save()` belongs to it, not to the repository.

## Cross-cutting

### ❌ Adding NuGet packages to the Domain project
Domain references SharedKernel ONLY. Adding `FluentValidation`, `EntityFrameworkCore`, or any other NuGet to Domain breaks layer purity.

### ❌ Domain depending on logging frameworks
`Serilog`, `Microsoft.Extensions.Logging` in Domain — coupling to infrastructure. Domain events carry observable state; logging happens in Application handlers.

### ❌ Domain depending on validation frameworks
`FluentValidation` in Domain. Validation in the aggregate uses `ArgumentException` (precondition) or `Result.Failure` (expected failure). FluentValidation belongs to Application as pipeline behavior on Commands/Queries.
