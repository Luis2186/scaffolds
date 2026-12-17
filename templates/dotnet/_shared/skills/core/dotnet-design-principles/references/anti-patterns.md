# Anti-Patterns: Principles Misused

This file is the consolidated list of design-principle misuses the codebase MUST refuse. Each entry pairs the misused principle with the specific failure mode.

## SOLID misuses

### ❌ "Single Responsibility" used to justify one-method classes
A class with `void Execute()` and `bool CanExecute()` named `OrderValidationStrategy` is not following SRP — it's following misunderstood OOP. A method is not a "responsibility". A responsibility is a REASON TO CHANGE driven by a stakeholder group.

### ❌ Introducing an interface "in case we need a second implementation"
Speculative DIP. If there is no second implementation today (a test fake counts), the interface adds friction without protection. Wait for the second implementation to appear; introduce the interface then.

### ❌ Generic abstract base classes for every aggregate
`AggregateRoot<TId>` from SharedKernel is fine — it earns its keep by encoding the `IDomainEvent` accumulation pattern reused by every aggregate. `BaseEntity` further wrapped in `BaseSalesEntity` further wrapped in `BaseAuditableSalesEntity` is over-engineering. Inheritance is one of the most expensive coupling tools — use it sparingly.

### ❌ "Open/Closed" interpreted as "every class must have an extension point"
OCP applies where the extension point is REAL: pipeline behaviors, strategy pluggable at config time, adapters at infrastructure boundaries. A `CreateOrderCommandHandler` with no foreseeable extension does NOT need a `CreateOrderCommandHandlerBase` to subclass.

### ❌ Wide "service" classes claiming to be SRP because they "do business stuff"
`OrderService` with 20 methods is the opposite of SRP. The way to satisfy SRP for module operations is to split into per-feature handlers (CQRS slices), not into per-method classes.

### ❌ "Liskov" cited to refuse composition over inheritance
LSP is about substitutability when inheritance EXISTS. It is not a mandate to use inheritance. If you can choose composition (you almost always can in C#), do.

### ❌ "Interface Segregation" used to create one-method interfaces by reflex
`IOrderReader` with `GetByIdAsync` and `ListByCustomerAsync` is fine. Splitting into `IOrderGetByIdReader` and `IOrderListReader` adds DI noise without protecting clients (no client legitimately depends on one but not the other).

## DRY misuses

### ❌ "Don't Repeat Yourself" applied to coincidentally similar code
Two methods with identical bodies that encode DIFFERENT concepts must remain separate. Extracting them creates accidental coupling. The signal: the helper's name has to be generic because no single concept describes it.

### ❌ "DRY" applied to Request DTOs and Commands
They look the same. They are different contracts (one public, one internal). Keep them separate by Hard Rule.

### ❌ "DRY" applied to Response DTOs and Entities
Same reason. The entity is internal; the Response is the API contract.

### ❌ Extracting a "base query" for read handlers because the first lines repeat
`db.Orders.AsNoTracking().Where(o => o.CustomerId == id)` repeated across three handlers is cheap. Extracting it creates a helper whose first parameter inevitably becomes "what kind of filter, projection, tracking mode do you want?" — accidental coupling worse than the duplication.

### ❌ Centralizing string constants that have no business meaning
`public const string Json = "application/json";` is not knowledge being shared. It's a literal. Inlining it is fine; centralizing it just creates an extra import.

### ❌ Extracting before the Rule of Three
At the first or second occurrence, you don't yet know which axes will vary. Wait for the third sample to inform the abstraction's actual shape.

## KISS misuses

### ❌ "KISS" interpreted as "minimize lines of code"
A 5-line clever method that requires explanation is NOT simpler than a 30-line straightforward method. KISS measures the READER's cognitive load, not the writer's keystrokes.

### ❌ Using LINQ chains so dense the intent is obscured
LINQ is great when it reveals intent (`orders.Where(o => o.IsActive).Select(o => o.Reference)`). It's bad when it hides intent (`orders.GroupBy(o => o.CustomerId).SelectMany(g => g.OrderBy(o => o.CreatedAt).TakeWhile(...).Aggregate(...))`). Break it up.

### ❌ Generic `Result<T, TError>` with multiple type parameters
`Result<T, TError>` reads worse than `Result<T>` for marginal gain. The convention is `Result<T>` with a single `Error` type — the discriminated-unions discipline lives in `ErrorType`, not in the generic.

### ❌ Configuration via 12 environment variables instead of one JSON section
"Maximum flexibility" via flat env vars produces incomprehensible `appsettings.json`. Group config in nested sections with typed `IOptions<T>` classes.

## YAGNI misuses

### ❌ Plugin systems built before the first plugin
A `IPluginLoader` framework with no plugin to load is pure cost.

### ❌ Eventing infrastructure before the first cross-module event
Outbox tables, dispatchers, MassTransit wireup — all valid when the second module needs to react to the first. Premature, they sit dormant and rot.

### ❌ Feature flags for changes that are not in flight
A feature flag is a temporary safety net during rollout. Permanent flags are configuration; they belong in `IOptions<T>`. Dormant flags are dead code masquerading as flexibility.

### ❌ "Make it configurable" without two real configurations
A timeout, a retry count, a pool size — each is a candidate for configuration ONLY when there are at least two real values from real environments.

### ❌ Generic message bus for a single producer-consumer pair
At one producer and one consumer, a direct method call wins. Introduce the bus when there are two consumers or two producers with similar messages.

### ❌ Multi-tenant infrastructure before the second tenant
Tenant isolation is one of the most expensive cross-cutting concerns. Build it when the second tenant arrives — not before.

## Cross-principle misuses

### ❌ Citing a principle WITHOUT a concrete cost being avoided
"SRP" as a one-word PR comment is not feedback. The full feedback is "SRP — this class will be edited by both the sales team for order rules AND the security team for visibility policies. Split."

### ❌ Calling refactors "cleanup" without justification
Refactors carry risk. Each one needs a stated cost it avoids. "Cleanup" without a why is moving boxes for the sake of motion.

### ❌ Pattern-matching architecture from blog posts to a project that doesn't need it
"Hexagonal Architecture", "Clean Architecture", "Event Sourcing", "CQRS with separate read DB" are good FOR their use cases. Apply them when your project has the use case, not because they are reputable.

### ❌ Inheriting principles by team membership instead of by problem
"We always use Mediator" or "we always use abstract base classes" applied without reading the current problem. Each problem deserves a fresh design decision; team standards are starting points, not endpoints.

### ❌ Refusing to write inline code "because we always abstract"
Inline code is fine when the problem is contained. The "always abstract" reflex inverts cause and effect.

### ❌ The "all-or-nothing" trap
Citing a principle to justify a sweeping change ("we need to apply CQRS across the codebase NOW") instead of an incremental, justified application. Most architecture decisions are local. Sweeping is rarely the right granularity.

## Cultural pattern: cargo-cult applied to .NET conventions

### ❌ Generic repository because "it's the .NET way"
The generic repository was popular in 2015-era ASP.NET. With EF Core, DbContext IS the repository. Adding `IRepository<T>` on top of it is layering for the sake of layering.

### ❌ Unit of Work pattern on top of EF Core's DbContext
DbContext IS a Unit of Work. Wrapping it is double-counting.

### ❌ AutoMapper because "everyone uses AutoMapper"
The Hard Rules ban it. Manual mapping is the convention. Cargo-culting AutoMapper into a code review is not a valid override.

### ❌ Three-letter prefixes on every class (`SvcOrderManager`, `RepoOrder`, `DalUser`)
Hungarian-notation revival. The csproj boundary already tells you what layer a class lives in.

### ❌ "Manager" / "Helper" / "Util" classes
The names betray a missing concept. `OrderManager` should be `OrderService`, `OrderQueries`, or split into per-feature handlers. `Util` and `Helper` should be named after WHAT they help WITH.

## The corrective question

When tempted to apply a principle, ask: "What COST am I avoiding by spending this complexity?"

If the answer names a concrete bug, a concrete review friction, a concrete test difficulty, or a concrete breaking change for consumers, the complexity is justified. If the answer is vague ("flexibility", "best practice", "the right way"), it is not.
