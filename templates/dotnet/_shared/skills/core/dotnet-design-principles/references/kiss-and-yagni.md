# KISS and YAGNI

Two principles that go together: KISS asks "is the current shape as simple as it can be for the reader?", YAGNI asks "is the current shape only as complex as TODAY justifies?"

Both fight the same enemy: complexity introduced without a present, concrete cost being avoided.

## KISS — Keep It Simple, Stupid

The original phrasing (Kelly Johnson, Lockheed) was about aircraft maintenance: a design must be simple enough that an average mechanic can repair it under field conditions.

The software translation:

> A piece of code should be simple enough that a competent developer can understand it WITHOUT shared context.

The READER is the constraint, not the writer. A clever one-liner that needs a sentence of explanation is failing KISS even if it has fewer lines.

### What "simple" measures

NOT lines of code. NOT cleverness. The measure is **cognitive load**: how many distinct concepts and indirections must the reader hold in mind simultaneously to predict behavior?

```csharp
// Option A: 5 lines, hard to read
return source.Aggregate(seed, (acc, x) => acc with { Total = acc.Total + x.Amount, Count = acc.Count + 1 });

// Option B: 8 lines, easy to read
var result = seed;
foreach (var item in source)
{
    result = result with { Total = result.Total + item.Amount };
    result = result with { Count = result.Count + 1 };
}
return result;
```

Option B is longer but simpler for the reader. KISS prefers B in most situations. Option A earns its place when the team is fluent in Aggregate idioms AND the operation is well-known.

### KISS applied to a modular monolith

Some choices that reflect KISS:

- **Controllers thin, handlers do the work.** Reader of the controller sees one path: parse → send → return. No branching, no try/catch, no fallback logic.
- **Manual mapping with extension methods.** No reflection, no convention magic. The reader can follow the data shape change without leaving the file.
- **Single `Result<T>` return type.** No mix of exceptions for "expected" failures and Results for others. One pattern, applied everywhere.
- **One `DependencyInjection.cs` per module.** No three-file split that forces the reader to chase registrations across files.

Some choices that violate KISS and should be rejected:

- AutoMapper / Mapster — runtime convention magic. Reader cannot see the mapping by reading the call site.
- Generic repositories with deep inheritance hierarchies — many abstraction layers, little payoff.
- "ServiceFactoryProvider that resolves the right strategy via reflection at runtime" — reader cannot predict behavior without running it.

### The KISS test

After writing code, read it cold. Pretend you have never seen the codebase. Can you predict what each line does WITHOUT looking at definitions elsewhere?

- If yes, KISS is honored.
- If no, the complexity is leaking. Either rename to make intent explicit, or simplify the structure.

## YAGNI — You Aren't Gonna Need It

Coined in XP. The full version: "You aren't gonna need it" — and even if you do, you almost certainly can't predict the shape of the need accurately enough to design for it now.

Speculative flexibility loses to concrete code on three axes:

1. **Cost today.** Building the abstraction takes time you do not have.
2. **Cost tomorrow.** Maintaining the abstraction (tests, docs, mental model) is forever.
3. **Wrong shape.** When the real need arrives, the abstraction is usually slightly off — and refactoring an abstraction is harder than building one.

### YAGNI applied

```csharp
// NO: speculative flexibility
public interface IOrderReferenceStrategy
{
    string Generate(string customerCode);
}

// "We might want different reference strategies for different customer tiers"
// — said a developer who has not yet been asked for one.
```

```csharp
// YES: concrete code
public sealed class Order
{
    public static Order Create(CustomerId customerId, string reference, /* ... */) {
        // straightforward construction, no strategy plumbing
    }
}
```

When and if a real second strategy need appears, introduce the interface THEN. The refactor is mechanical and you know the actual axes that vary.

### Concrete YAGNI decisions for a modular monolith

- **Start with one or two modules**, not five. Promote folders to modules when they earn the boundary.
- **No `PublicContracts.csproj` on day one.** Create when the second module actually needs cross-module data.
- **No outbox table on day one.** Build when the second module needs to react to the first.
- **No custom `IDateTimeProvider` / `IClock` interface at all.** .NET 8+ ships `TimeProvider` as the platform abstraction. Register once with `services.AddSingleton(TimeProvider.System)` and use `FakeTimeProvider` in tests.
- **No "configurable everything" via feature flags.** Flags exist for specific in-flight changes, removed when the change ships.

Concrete decisions that look like YAGNI violations but are NOT:

- API versioning from day one. WHY: switching to versioning AFTER the API is consumed is a breaking change. Cost-to-add later is much higher than cost-to-keep from day one.
- `IExceptionHandler` chain (Validation + DbUpdate + Global) from day one. WHY: error responses are part of the contract; building a partial system that someday gets a global handler means consumers cannot rely on the contract.
- ArchitectureTests from day one. WHY: enforcement value compounds; adding tests after the fact catches existing violations as a flood.

The difference: things you can add LATER without breaking consumers are good YAGNI candidates. Things that become breaking changes if added later are NOT YAGNI candidates.

### The YAGNI test

Before adding an abstraction or layer, ask:

1. Is there a CONCRETE need today (not "we might")?
2. If I add this LATER, what is the cost? (Breaking change to consumers? Just an internal refactor?)
3. What does this abstraction COST forever (tests, docs, indirection in the reader's mind)?

If 1 is "no" AND 2 is "just an internal refactor", do NOT add it now. If 1 is "no" but 2 is "breaking change to consumers", weigh the cost-to-add-later vs cost-of-carrying.

## KISS and YAGNI together

A team that applies both consistently produces:

- Codebases where reading code reveals behavior without indirection.
- Architectures where every abstraction has a specific, namable reason to exist.
- Reviews where adding complexity requires justification with a concrete cost being avoided.

A team that applies neither produces:

- Codebases where every concept has an interface, every interface has a factory, and every factory has an options object.
- Architectures where adding a feature touches eight files because "that's how we do it".
- Reviews where complexity is added because "we should follow the pattern".

The work of a senior engineer is largely the discipline of REMOVING complexity, not adding it. The hardest line of code to write is the one that says "we don't need that here".

## When KISS and YAGNI seem to conflict with SOLID

SOLID points toward abstraction; KISS and YAGNI point toward concrete code. They do not actually conflict — they conflict only with MISAPPLIED SOLID.

The fix: cite SOLID with the cost it avoids. If you cannot name the cost, the SOLID application is speculative and KISS/YAGNI win.

When SOLID is correctly applied (real second implementation, real test fake needed, real boundary that must be enforced), the abstraction is justified — and KISS/YAGNI agree because there IS a concrete reason to spend the complexity.
