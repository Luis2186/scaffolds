# DRY vs Accidental Coupling

DRY is the most misused principle in modern codebases. The misuse takes a real pain (duplicated knowledge) and replaces it with a worse pain (accidental coupling).

## What DRY actually says

> Every piece of KNOWLEDGE must have a single, unambiguous, authoritative representation within a system. — Hunt & Thomas, "The Pragmatic Programmer"

The key word is KNOWLEDGE. Not "code that looks similar". Not "two methods with the same signature". KNOWLEDGE: a fact about the business or the system that has one correct value.

## When DRY pays off (real cases)

### Same business rule encoded in multiple places

```csharp
// Before — same rule, two locations:

// Controller validation
if (!email.Contains('@') || email.Length > 320) return BadRequest("...");

// Domain entity factory
public static User Create(string email, ...) {
    if (!email.Contains('@')) throw new ArgumentException("...");
    if (email.Length > 320) throw new ArgumentException("...");
}
```

This IS duplicated knowledge. The rule "what is a valid email" lives in two places. Change one without the other and the system contradicts itself.

Fix: the rule lives in the Domain (in `Email` value object or in `User.Create`). The controller's validation just calls into it.

### Configuration constants

```csharp
// Module A
public const int MaxRetries = 3;
public const int RetryDelayMs = 5000;

// Module B (independent file)
public const int MaxRetries = 3;
public const int RetryDelayMs = 5000;
```

Same configuration knowledge, two locations. Centralize in `IOptions<RetryOptions>` bound from `appsettings.json`.

### Polysemy in error codes

```csharp
// Three places that need to know "the error code for order-not-found":
throw new Exception("Sales.Order.NotFound");
return Result.Failure("Sales.Order.NotFound", ...);
[ProducesResponseType(/* error contract references "Sales.Order.NotFound" */)]
```

Centralize in `OrderErrors.NotFound(...)` factory. The string lives ONCE.

## When DRY hurts (accidental coupling)

### Two methods that LOOK alike but encode different concepts

```csharp
// Sales module: validate an order reference
public static bool IsValidReference(string reference) =>
    !string.IsNullOrWhiteSpace(reference) && reference.Length <= 200;

// Audit module: validate an audit actor label
public static bool IsValidLabel(string label) =>
    !string.IsNullOrWhiteSpace(label) && label.Length <= 200;
```

The bodies are identical TODAY. The temptation: "extract `IsValidBoundedString(name, 200)` and reuse it."

DON'T. Why?

- An `order_reference` and an `audit_actor_label` are different DOMAIN CONCEPTS that happen to share a shape today.
- Tomorrow the order reference might need uppercase normalization or reserved-prefix checks. The audit label might need email-pattern validation. The shapes diverge.
- Once they share a helper, every change to one is a question about the other ("should this affect labels too?"). The shared helper grows accidental options (`IsValidBoundedString(name, 200, normalize: true, allowSymbols: false, ...)`). The cure is worse than the disease.

The signal that you are in this trap: the helper's name has to be generic ("ValidateBoundedString") because no single business concept describes it.

### Same shape, different lifetimes

```csharp
// Controller: parse an HTTP request body
public sealed record CreateOrderRequest(string Reference, string? Notes);

// Domain command: trigger a domain operation
public sealed record CreateOrderCommand(string Reference, string? Notes);
```

These look identical. The `vsa-architecture` Hard Rules say NEVER use one as the other. Why?

- `CreateOrderRequest` is part of the HTTP API contract. Versioned; a breaking change requires v2.
- `CreateOrderCommand` is internal to the module. Free to evolve without external impact.
- If you DRY them today, tomorrow the team adds a field to the Command for an internal audit need — and accidentally exposes it on the public API.

Two records with identical fields = two contracts that happen to align. DRY would couple them. Keep them apart.

### Same SQL skeleton across queries

```csharp
// Three handlers that each have:
var query = db.Orders.AsNoTracking().Where(o => o.CustomerId == customerId);
// ... then they each filter, project, and order differently
```

The shared three lines look like duplication. They are not. Each handler is encoding a different read.

Extracting a `GetOrdersBaseQuery(customerId)` would push the shared part into one place — and the next time someone needs the base WITHOUT `AsNoTracking`, they would either bypass the helper (defeating it) or add an `enableTracking: true` parameter (signaling accidental coupling).

Keep the three lines inline. The repeated keystrokes are cheap; the coupling is not.

## The test: name the knowledge

Before extracting common code, write a sentence that names the KNOWLEDGE the extraction would centralize:

- "The rule for what counts as a valid email" — knowledge. Extract.
- "The retry policy our team uses" — knowledge. Extract.
- "The shape of a bounded ASCII string up to N chars" — NOT knowledge. It's a coincidence.
- "How to start an EF query against orders" — NOT knowledge. It's syntax.

If you cannot name the knowledge, you are seeing coincidental similarity. Leave the code alone.

## Where DRY applies inside a modular monolith

- `Result` + `Error` types live ONCE in `SharedKernel`.
- Error code strings centralized in `XErrors` static classes per aggregate.
- Common analyzer + style settings in `Directory.Build.props` + `.editorconfig` (not per-project).
- Cross-cutting Mediator pipeline behaviors (validation, logging, audit) registered ONCE.

## Where DRY explicitly does NOT apply

- Request DTOs vs Commands (two contracts, intentionally separate).
- Response DTOs vs Entities (two contracts, intentionally separate).
- Per-module `IEntityTypeConfiguration<T>` files (each entity has its own; no "common configuration" helper).
- Per-module `DependencyInjection.cs` files (each registers what IT needs, no generic `RegisterAModule(...)` helper).
- Anti-patterns sections inside each skill's references (duplication with the consolidated `anti-patterns.md` is intentional — different access paths for the same warnings).

## A practical rule

When in doubt, accept three repetitions before extracting. The Rule of Three: at the third repeated occurrence with the SAME knowledge, extract. Below three, the duplication is cheaper than the abstraction.

The Rule of Three also means: at the first or second occurrence, the abstraction would be premature — you do not yet know which axes vary and which stay constant. Wait for the third sample to inform the abstraction's shape.
