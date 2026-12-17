# Validator Patterns

Reference for the rule shapes you'll actually use. Each example assumes the message is a `sealed record` (Command or Query).

## The basic skeleton

```csharp
// Application/Orders/CreateOrder/CreateOrderCommandValidator.cs
using FluentValidation;

namespace MyApp.Modules.Sales.Application.Orders.CreateOrder;

internal sealed class CreateOrderCommandValidator
    : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(c => c.CustomerId)
            .NotEmpty()
            .WithErrorCode("Sales.Order.CustomerId.Empty")
            .WithMessage("CustomerId is required.");

        RuleFor(c => c.Reference)
            .NotEmpty()
                .WithErrorCode("Sales.Order.Reference.Empty")
                .WithMessage("Reference is required.")
            .MaximumLength(200)
                .WithErrorCode("Sales.Order.Reference.TooLong")
                .WithMessage("Reference cannot exceed 200 characters.");

        RuleFor(c => c.Notes)
            .MaximumLength(1000)
                .WithErrorCode("Sales.Order.Notes.TooLong")
                .WithMessage("Notes cannot exceed 1000 characters.")
            .When(c => c.Notes is not null); // AllValidators default — fine here because only MaximumLength precedes this.
                                              // See advanced-rules.md for the ApplyConditionTo.CurrentValidator caveat.
    }
}
```

Notice: every TERMINAL rule has `WithErrorCode` + `WithMessage`. The code is stable, the message can be localized later.

## Built-in rules used most often

| Rule | What it checks |
|---|---|
| `.NotNull()` | Property is not null. |
| `.NotEmpty()` | Property is not null and not "empty" (empty string, default Guid, empty collection). |
| `.MaximumLength(n)` | String length ≤ n. |
| `.MinimumLength(n)` | String length ≥ n. |
| `.Length(min, max)` | Both. |
| `.Matches(pattern)` | Regex match. |
| `.EmailAddress()` | Format only — does not check the domain exists. |
| `.GreaterThan(x)` / `.LessThan(x)` | For numbers and dates. |
| `.InclusiveBetween(min, max)` | Closed range. |
| `.Must(predicate)` | Custom sync predicate. |
| `.MustAsync(asyncPredicate)` | Custom async predicate (DB checks, external APIs). |

For strings, prefer specific rules (`MaximumLength`, `Matches`) over `Must(...)`. The framework can describe the failure better.

## Conditional rules: `When` / `Unless`

```csharp
// Notes only validated when present
RuleFor(c => c.Notes)
    .MaximumLength(1000)
        .WithErrorCode("Sales.Order.Notes.TooLong")
        .WithMessage("Notes cannot exceed 1000 characters.")
    .When(c => c.Notes is not null);

// Discount required when DiscountType is set
RuleFor(c => c.DiscountAmount)
    .GreaterThan(0)
        .WithErrorCode("Sales.Order.DiscountAmount.MustBePositive")
        .WithMessage("Discount amount must be positive.")
    .When(c => c.DiscountType is not null);

// Inverse — only when status is NOT cancelled
RuleFor(c => c.ConfirmedAt)
    .NotNull()
        .WithErrorCode("Sales.Order.ConfirmedAt.Required")
        .WithMessage("ConfirmedAt is required for confirmed orders.")
    .Unless(c => c.Status == OrderStatus.Cancelled);
```

`When` / `Unless` can apply to a single rule or to a block:

```csharp
When(c => c.DiscountType is not null, () =>
{
    RuleFor(c => c.DiscountAmount).GreaterThan(0)
        .WithErrorCode("...").WithMessage("...");

    RuleFor(c => c.DiscountReason).NotEmpty()
        .WithErrorCode("...").WithMessage("...");
});
```

## Cross-field rules

When the rule depends on multiple properties of the SAME message:

```csharp
RuleFor(c => c)
    .Must(c => c.StartsAt < c.EndsAt)
        .WithErrorCode("Sales.Promotion.DateRange.Invalid")
        .WithMessage("StartsAt must be before EndsAt.");
```

The `RuleFor(c => c)` projects the WHOLE message so the predicate sees every field.

Alternative for cleaner errors targeting a specific property:

```csharp
RuleFor(c => c.EndsAt)
    .GreaterThan(c => c.StartsAt)
        .WithErrorCode("Sales.Promotion.EndsAt.BeforeStart")
        .WithMessage("EndsAt must be after StartsAt.");
```

The second form attaches the error to `EndsAt`, which the client UI can use to highlight the right field.

## Async rules (DB-aware checks)

Use when the rule depends on the database — e.g. uniqueness pre-check or FK existence.

```csharp
internal sealed class CreateOrderCommandValidator
    : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator(SalesDbContext db)
    {
        RuleFor(c => c.CustomerId)
            .MustAsync(async (customerId, ct) =>
                await db.Customers.AnyAsync(c => c.Id == CustomerId.From(customerId), ct))
            .WithErrorCode("Sales.Order.CustomerId.NotFound")
            .WithMessage("The specified customer does not exist.");
    }
}
```

### When async DB rules are appropriate vs not

**Appropriate**:
- Improving UX: catch FK or uniqueness violations BEFORE attempting a save.
- Lookup tables where the answer is stable (does the country code exist? is the currency supported?).

**Inappropriate as the sole defense**:
- Race-prone uniqueness (`Reference is unique per Customer`). Two concurrent requests can both pass the check and both succeed at INSERT. The DATABASE constraint is the authoritative defense. The validator is best-effort UX.
- High-cost queries. The validator runs on every request; expensive validation = expensive endpoints.

**Decision rule**: for race-prone uniqueness, ALSO put a unique index in the DB and translate the resulting `DbUpdateException` (the unique constraint violation) into a 409 via `DbUpdateExceptionHandler`. The validator is the fast path; the DB is the truth.

## Child collection rules

```csharp
RuleFor(c => c.Lines)
    .NotEmpty()
        .WithErrorCode("Sales.Order.Lines.Empty")
        .WithMessage("An order must have at least one line.");

RuleForEach(c => c.Lines)
    .SetValidator(new OrderLineValidator());
```

Where `OrderLineValidator : AbstractValidator<OrderLineRequest>` validates each child. The errors come back with property paths like `Lines[0].Quantity`.

## Reusable rule extensions

When the same rule appears in 3+ validators, extract it:

```csharp
// In Application/Common/ValidationRules.cs
internal static class ValidationRules
{
    public static IRuleBuilderOptions<T, string> ValidReference<T>(
        this IRuleBuilder<T, string> rule)
        => rule
            .NotEmpty()
                .WithErrorCode("Common.Reference.Empty")
                .WithMessage("Reference is required.")
            .MaximumLength(200)
                .WithErrorCode("Common.Reference.TooLong")
                .WithMessage("Reference cannot exceed 200 characters.")
            .Matches(@"^[A-Z0-9\-]+$")
                .WithErrorCode("Common.Reference.InvalidFormat")
                .WithMessage("Reference must contain only uppercase letters, digits, and dashes.");
}

// Usage
RuleFor(c => c.Reference).ValidReference();
```

Don't extract preemptively. Wait for the third occurrence.

## Validator inheritance

You CAN inherit one validator from another, but it usually hurts readability. Prefer composition via `RuleForEach` + `SetValidator(...)` and shared rule extensions.

## Error message templates

FluentValidation supports placeholders:

```csharp
RuleFor(c => c.Reference)
    .MaximumLength(200)
    .WithErrorCode("Sales.Order.Reference.TooLong")
    .WithMessage("Reference cannot exceed {MaxLength} characters (got {TotalLength}).");
```

Built-in placeholders: `{PropertyName}`, `{PropertyValue}`, `{ComparisonValue}`, `{MaxLength}`, `{MinLength}`, `{TotalLength}`. The exact set depends on the rule.

Custom placeholders are possible with `.WithMessage((c, v) => $"...")` lambdas, but readability suffers — use sparingly.

## When NOT to validate in the Validator

Some checks belong in the **Domain entity factory**, not the validator:

- Invariant: an Order must always have at least one Line. → Enforced by `Order.Create(...)` throwing if lines is empty.
- Invariant: `Confirm()` can only be called on a Draft order. → Enforced inside `Confirm()`.

The Validator's job is **input shape**. The Domain's job is **invariants**. Don't duplicate.

Rule of thumb: if the check fails for "the user sent something nonsensical", it's a validator concern. If it fails for "the application logic would corrupt state", it's a domain concern.
