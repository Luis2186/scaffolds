# When to Extract vs Tolerate Duplication

This file is the gap-analysis companion to [dry-vs-coupling](dry-vs-coupling.md). That file establishes WHAT DRY means and when it hurts. This file gives you the **decision framework**: which duplications to act on, when to wait, and which must NEVER be DRY'd.

## The Two Failure Modes

Every codebase lives between two failure modes. The goal of this framework is the middle path.

| Failure mode | Symptom | Cost |
|---|---|---|
| **Copy-paste rot** (never extract) | Business rule lives in 7 handlers; changing it requires finding all 7 | Bugs from divergence; change amplification |
| **Premature abstraction** (extract too early) | Helper with 6 boolean parameters evolved by accumulating all callers' special cases | Accidental coupling; surprises when one caller's need bleeds into another |

Both are real harms. Choosing the right moment to extract is the skill.

## The Rule of Three — Enforced

Wait until you have **three real occurrences** of the SAME knowledge before abstracting.

- **First occurrence**: write it inline. You do not know the shape yet.
- **Second occurrence**: copy it. Two is a coincidence. You still do not know which axes vary.
- **Third occurrence**: now you have three samples. Extract — using the shape that all three agree on.

Extracting at the second occurrence means you designed the abstraction from one data point. The abstraction's shape is often wrong, and you will pay to fix it when the third variant arrives.

The Rule of Three is a patience rule, not a permission rule. Three occurrences of COINCIDENTAL similarity do not trigger extraction — only three occurrences of the SAME KNOWLEDGE do.

## What "Same Knowledge" Means

Before extracting, write one sentence that names the knowledge:

- "The rule for what counts as a valid email" → extract. It is business knowledge with one correct answer.
- "The cancellation rules for a shipment" → extract into the domain model (method on `Shipment`).
- "A non-null string shorter than 200 chars" → do NOT extract. It is a shape coincidence, not knowledge.
- "How to start an EF query with AsNoTracking" → do NOT extract. It is syntax, not business fact.

If the sentence requires a generic word ("bounded", "common", "shared", "utils") because no specific concept describes it, the extraction is premature.

## DTOs Are NOT Shared Across Features/Slices

Each feature owns its request and response shapes. This is a Hard Rule, not a suggestion.

```csharp
// Feature A
public sealed record CreateShipmentRequest(string ProductId, int Quantity, string? Notes);
public sealed record CreateShipmentResponse(Guid ShipmentId, string TrackingCode);

// Feature B — looks identical today
public sealed record ProcessShipmentRequest(string ProductId, int Quantity, string? Notes);
public sealed record ProcessShipmentResponse(Guid ShipmentId, string TrackingCode);
```

Do NOT create a shared `ShipmentRequest` DTO to DRY these.

**Why not?**
- `CreateShipmentRequest` is the HTTP contract for creation. `ProcessShipmentRequest` is the contract for processing. They represent different operations and evolve independently.
- Three months from now, processing may require an `AuthorizedBy` field; creation may add `ScheduledFor`. If they are shared, EVERY CALLER OF BOTH is affected by EITHER change.
- The shared DTO grows booleans (`IsProcessing: true`) or nullable fields to accommodate both callers. It becomes an implicit enum with two modes — a well-known antipattern.

**The concrete rule**: if a DTO is named after a FEATURE ACTION (Create, Update, Process, Cancel), it belongs to that feature. Period.

Response shapes are equally subject to this rule. A search-result response and a detail-view response that happen to share 10 fields will diverge. Keep them separate.

## Share Through the Domain Model, Not Shared Helpers

When real business logic repeats across features, the correct place to centralize it is the DOMAIN MODEL, not a shared helper layer.

### The wrong way — shared service / helper

```csharp
// Common/Helpers/ShipmentValidationHelper.cs
public static class ShipmentValidationHelper
{
    public static bool CanCancel(ShipmentStatus status, DateTime createdAt)
        => status is ShipmentStatus.Pending or ShipmentStatus.Confirmed
           && (DateTime.UtcNow - createdAt).TotalHours < 48;
}
```

`ShipmentValidationHelper` is a grab-bag that grew from a business concept that should live in the domain. Its name signals the failure: it contains knowledge ABOUT `Shipment` that belongs ON `Shipment`.

### The correct way — domain method

```csharp
// Domain/Shipment.cs
public sealed class Shipment
{
    public bool CanBeCancelled()
        => Status is ShipmentStatus.Pending or ShipmentStatus.Confirmed
           && (DateTime.UtcNow - CreatedAt).TotalHours < 48;
}
```

Multiple features can call `shipment.CanBeCancelled()`. They are sharing through a well-defined domain boundary, not through a "helper" grab-bag. If the cancellation rule changes, there is one place to change it.

The same pattern applies to value objects:

```csharp
// Two features that need to validate an email — both call:
var email = Email.Create(raw); // throws or returns a value object
// The validation rule lives in Email.Create, not in each handler
```

### When a domain service is warranted

Some rules span multiple aggregates and genuinely cannot live on a single entity. A domain service is appropriate here:

```csharp
// Domain/Services/IShipmentEligibilityService.cs
public interface IShipmentEligibilityService
{
    bool CanProcessWith(Shipment shipment, Product product);
}
```

The key difference from a helper: the domain service has a **specific, named concept** ("shipment eligibility"), takes **domain objects** as arguments (not primitives), and the rule it encodes would not fit cleanly on either aggregate alone.

## Infrastructure Concerns: Safe to Share

Technical infrastructure is the ONE area where sharing by default is correct:

- Logging pipeline behaviors
- Caching decorators
- Retry policies (centralized in `IOptions<RetryOptions>`)
- Health check registrations
- HTTP client base configuration
- `IClock`, `IIdGenerator`, `IHasher` — utility services with no business specificity

Infrastructure code changes when libraries upgrade — rare events that affect all consumers equally. There is no risk of one feature's evolution bleeding into another.

**Poor names signal hidden business logic:**
- `OrderHelper` — contains business logic masquerading as infrastructure
- `CommonValidation` — often feature-specific validation bundled into one class
- `ProductUtils` — unclear responsibility; almost certainly a grab-bag

If the helper's name needs a domain noun (`Order`, `Product`, `Shipment`), the logic belongs in that domain concept, not in a shared helper.

## Composition Over Inheritance for Application Logic

Do not use base handler classes to share behavior across features:

```csharp
// ❌ — inheritance coupling
public abstract class ShipmentCommandHandlerBase
{
    protected async Task<Shipment> LoadAndValidateAsync(Guid id) { ... }
}

public class CreateShipmentHandler : ShipmentCommandHandlerBase { ... }
public class CancelShipmentHandler : ShipmentCommandHandlerBase { ... }
```

When `LoadAndValidateAsync` needs a flag for `CancelShipmentHandler`, the base class changes and ALL subclasses are re-compiled and re-tested. Features that share a base class cannot evolve independently.

Use composition:

```csharp
// ✅ — inject the shared capability
public class CancelShipmentHandler(
    AppDbContext db,
    IShipmentEligibilityService eligibility) { ... }
```

The handler composes what it needs. If `CancelShipmentHandler` needs something unique, it adds it. No other handler is affected.

## Decision Matrix

| Duplication type | Action |
|---|---|
| Same business rule in < 3 places | Wait. Duplicate intentionally. |
| Same business rule in 3+ places | Extract to domain method / value object / domain service. |
| Two DTOs that look alike (different features) | Keep separate. They will diverge. |
| Two DTOs that ARE the same operation (true overlap) | Consolidate — but confirm they are truly the SAME contract. |
| Infrastructure utility repeated across modules | Extract to shared infrastructure immediately (no waiting). |
| Generic helper with vague name (`*Helper`, `*Util`, `*Common`) | Reject. Push to named domain concept or delete. |
| Base class for handlers | Refuse. Use composition / injected domain services. |
| EF query skeleton repeated across read handlers | Leave it. The skeleton is syntax, not knowledge. |

## The Gut Check

When you are about to extract, answer these three questions:

1. **Is this the third occurrence?** If no → wait.
2. **Can I name the knowledge in one specific sentence?** If no → coincidence, not duplication.
3. **Does the extracted unit have a name that belongs to the domain or infrastructure vocabulary?** If no (it's generic) → it's a grab-bag in disguise.

All three must be YES before extraction. If any is NO, the duplication is cheaper than the abstraction.
