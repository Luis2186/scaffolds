# SOLID applied

The classic five — Single Responsibility, Open/Closed, Liskov Substitution, Interface Segregation, Dependency Inversion — with the misinterpretations corrected and examples drawn from a typical .NET aggregate.

## Single Responsibility (SRP)

**Robert C. Martin's clarification (often overlooked)**: a module should have ONE REASON TO CHANGE — and a "reason to change" comes from a specific group of stakeholders.

It is NOT "a class should do one thing". That phrasing leads to absurd granularity where every method becomes its own class.

### Good SRP

```csharp
// Domain: Order encapsulates the business rules for a customer order.
// Reason to change: the business defines what a valid order is.
public sealed class Order
{
    public OrderId Id { get; private set; }
    public CustomerId CustomerId { get; private set; }
    public string Reference { get; private set; }
    public OrderStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Order Create(CustomerId customerId, string reference, DateTimeOffset now) { /* ... */ }
    public Result Cancel(string reason, DateTimeOffset now) { /* ... */ }
    public Result MarkPaid(DateTimeOffset now) { /* ... */ }
}
```

`Order` has many methods but ONE reason to change: the domain rules of an order. Splitting `Create`, `Cancel`, `MarkPaid` into separate classes would NOT improve anything — they all change together when the rules change.

### Bad SRP

```csharp
// Two real reasons to change in one class.
public sealed class OrderService
{
    public async Task<Result<Guid>> CreateOrder(CreateOrderCommand cmd, CancellationToken ct) { /* business logic */ }
    public async Task SendOrderConfirmationEmail(Guid orderId) { /* email integration */ }
}
```

Reasons to change:
- Business changes order rules → method 1.
- Notifications team changes email vendor → method 2.

Different stakeholders, different change drivers. Split: the command handler does the business; an integration event handled by a notifications adapter does the email.

### The test

When you find yourself describing a class with "AND" — "manages orders AND sends emails AND writes audit logs" — SRP is likely violated. When the description is "the order enforces its rules", SRP is intact.

## Open/Closed (OCP)

**Open for extension, closed for modification.**

The MOST misinterpreted principle. People take it to mean "every class needs an abstraction so it can be 'extended later'". That's how dependency hell is born.

### Real OCP

OCP applies when there is a STABLE part of the code (the base) and a VARIABLE part (the extensions). The base should accept extensions WITHOUT being modified.

```csharp
// SHARED stable: pipeline behavior infrastructure.
public interface IPipelineBehavior<TRequest, TResponse>
{
    Task<TResponse> Handle(TRequest request, MessageHandlerDelegate<TRequest, TResponse> next, CancellationToken ct);
}

// VARIABLE extensions: new behaviors added without touching the dispatcher.
public sealed class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
{
    // ... validates with FluentValidation, returns Result.Failure on errors
}

public sealed class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    // ... emits structured log entries around the handler
}
```

Adding another behavior does NOT require modifying the dispatcher OR existing behaviors. That is OCP delivering its value.

### Anti-OCP

```csharp
// I might want to swap how the order reference gets generated, so I'll abstract:
public interface IOrderReferenceGenerator
{
    string Generate(CustomerId customerId);
}

public sealed class DefaultOrderReferenceGenerator : IOrderReferenceGenerator { /* ... */ }
```

Is there a second `IOrderReferenceGenerator` in the codebase or a concrete plan to add one? No. Then this is speculative abstraction — abstract today, regret tomorrow when the requirements move differently.

### The test

OCP earns its keep when there is a REAL pluggability boundary (test fakes count). For "future flexibility" without a concrete second implementation, the inline version wins.

## Liskov Substitution (LSP)

**Subtypes can substitute for their base type WITHOUT surprise.**

The "surprise" is changing preconditions (stricter) or postconditions (weaker) or invariants. Tools that check LSP statically are limited; the human reviewer is the enforcement.

### LSP violation example

```csharp
public interface IRepository<T>
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct);
}

public sealed class CachedRepository<T> : IRepository<T>
{
    public async Task<T?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) throw new ArgumentException("id");  // STRICTER precondition
        // ...
    }
}
```

The base contract did not say `id` must be non-empty. `CachedRepository` strengthens the precondition. Callers that worked against `IRepository<T>` now break. LSP violated.

### Practical use

A well-factored codebase uses few interfaces. The ones that exist (`ICommand`, `IQuery`, `IPipelineBehavior`, `IXReader`/`IXWriter`, etc.) have small, sharply-defined contracts — exactly the kind of contract where LSP is easy to honor.

When you DO inherit (rare in modern .NET designs that favor composition), check:
- Are arguments accepted in the override at least as permissive as the base?
- Are return values at least as informative as the base?
- Are exception conditions a subset of the base's exception conditions?

If any answer is "no", LSP is violated. Use composition instead.

## Interface Segregation (ISP)

**Clients should not depend on methods they do not use.**

In practice: prefer focused interfaces over wide ones. But do NOT split a coherent interface into many trivial ones for the sake of "granularity".

### Good ISP

```csharp
// Two clients with very different needs:
public interface IOrderReader
{
    Task<OrderSummary?> GetByIdAsync(OrderId id, CancellationToken ct);
    Task<IReadOnlyList<OrderSummary>> ListByCustomerAsync(CustomerId customerId, CancellationToken ct);
}

public interface IOrderWriter
{
    Task AddAsync(Order order, CancellationToken ct);
    Task UpdateAsync(Order order, CancellationToken ct);
}
```

A read handler depends on `IOrderReader`. A command handler depends on `IOrderWriter`. Neither depends on methods it does not use.

### Bad ISP (over-granular)

```csharp
public interface IOrderGetByIdReader { /* one method */ }
public interface IOrderListReader { /* one method */ }
public interface IOrderAdder { /* one method */ }
public interface IOrderUpdater { /* one method */ }
```

Splitting two coherent groups into four tiny ones makes the DI graph noisier without protecting any client. ISP is satisfied by keeping the natural grouping.

### Default for EF Core-backed modules

Use `DbContext` directly for most cases. Introduce `IOrderReader` / `IOrderWriter` only when:
- A real test needs to fake the reads/writes (and the test cost without the abstraction is high), OR
- A read implementation legitimately differs (cache, materialized projection, distinct datasource).

Otherwise the abstraction is friction without protection.

## Dependency Inversion (DIP)

**High-level modules depend on abstractions; low-level modules depend on abstractions. Both implementations depend on the abstraction.**

In a typical command handler:

```csharp
internal sealed class CreateOrderCommandHandler(
    AppDbContext db,               // concrete — coupling to EF accepted intentionally
    TimeProvider timeProvider      // abstraction — IS swappable (for tests via FakeTimeProvider)
) : ICommandHandler<CreateOrderCommand, Guid>
{
    // ...
}
```

### Where DIP is correctly NOT applied

`AppDbContext` is concrete. Why? Because:
- The handler IS the place that knows about persistence.
- Swapping EF for "another ORM" is not a real requirement.
- Abstracting `DbContext` behind `IAppContext` adds boilerplate without protecting anything.

### Where DIP IS correctly applied

`TimeProvider` is abstract. Why?
- Tests need to control the clock (otherwise time-dependent assertions are flaky).
- **The cost of the abstraction is zero** — `TimeProvider` is built-in to .NET 8+. Microsoft already paid the DIP price for us. `FakeTimeProvider` (from `Microsoft.Extensions.TimeProvider.Testing`) is the test seam.
- The protected boundary (test-controlled time) is real.

This is the IDEAL DIP example: when a real abstraction is needed AND the platform provides it, you skip building a custom one. Custom `IDateTimeProvider` / `IClock` / `ISystemClock` interfaces were the right call pre-.NET 8; they are NOT the right call after.

### The DIP test

Before introducing an interface, answer: "what concrete thing would I swap in for the production implementation?" If the answer is "a test fake" or "a different runtime adapter that already exists or is planned", DIP earns its keep. If the answer is "I don't know, just in case", do not abstract.

## When the principles point in different directions

Common case: SRP says "split this class", but YAGNI says "you do not have the second reason yet".

Resolution: YAGNI wins. SRP is about reasons to change — if there is only ONE reason to change today, the class has ONE responsibility today. When the second reason actually appears (different stakeholder, different team, different deployment cadence), split THEN.

The codebase you write today is a budget. Spend it on what is real, not on what might be.
