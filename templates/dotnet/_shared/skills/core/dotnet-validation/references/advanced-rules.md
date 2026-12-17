# Advanced FluentValidation Rules

Depth reference for nested validators, collections, async, conditional, reusable extensions, severity, and `WithState`. Assumes you've read `validator-patterns.md` for the basics.

## Nested / child validators

Use `SetValidator(new ChildValidator())` when a property is a complex type that has its own validation contract.

```csharp
internal sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(c => c.ShippingAddress)
            .NotNull()
                .WithErrorCode("Sales.Order.ShippingAddress.Required")
                .WithMessage("A shipping address is required.")
            .SetValidator(new AddressValidator());
    }
}

internal sealed class AddressValidator : AbstractValidator<AddressDto>
{
    public AddressValidator()
    {
        RuleFor(a => a.Street)
            .NotEmpty()
                .WithErrorCode("Common.Address.Street.Empty")
                .WithMessage("Street is required.");

        RuleFor(a => a.PostalCode)
            .NotEmpty()
                .WithErrorCode("Common.Address.PostalCode.Empty")
                .WithMessage("Postal code is required.")
            .Matches(@"^\d{5}$")
                .WithErrorCode("Common.Address.PostalCode.Invalid")
                .WithMessage("Postal code must be 5 digits.");
    }
}
```

Error paths cascade: `ShippingAddress.Street`, `ShippingAddress.PostalCode`. The client can target them directly.

**When to extract a child validator vs inline rules**: extract when the child type appears in more than one parent validator, or when the child type's rules are complex enough to warrant their own test class.

## Collection validation: `RuleForEach`

Validates every element in a collection individually. Pair with a guard rule on the collection itself.

```csharp
// Guard: the collection must exist and have at least one item
RuleFor(c => c.Lines)
    .NotEmpty()
        .WithErrorCode("Sales.Order.Lines.Empty")
        .WithMessage("An order must have at least one line.");

// Validate each element
RuleForEach(c => c.Lines)
    .SetValidator(new OrderLineValidator());
```

Error property paths use index notation: `Lines[0].Quantity`, `Lines[2].ProductId`.

**Inline predicate** (when a child validator is overkill):

```csharp
RuleForEach(c => c.Tags)
    .NotEmpty()
        .WithErrorCode("Sales.Order.Tags.ItemEmpty")
        .WithMessage("A tag cannot be empty.")
    .MaximumLength(50)
        .WithErrorCode("Sales.Order.Tags.ItemTooLong")
        .WithMessage("Each tag cannot exceed 50 characters.");
```

## Async rules: `MustAsync` and `CustomAsync`

> **Important:** Any validator that contains `MustAsync` or `CustomAsync` throws
> `AsyncValidatorInvokedSynchronouslyException` if `.Validate()` or `.TestValidate()`
> (synchronous) is called. Always use `.ValidateAsync()` / `.TestValidateAsync()` for
> validators with async rules.

### `MustAsync` — simple async predicate

```csharp
internal sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator(CatalogDbContext db)
    {
        RuleFor(c => c.Sku)
            .NotEmpty()
                .WithErrorCode("Catalog.Product.Sku.Empty")
                .WithMessage("SKU is required.")
            .MustAsync(async (sku, ct) =>
                !await db.Products.AnyAsync(p => p.Sku == sku, ct))
                .WithErrorCode("Catalog.Product.Sku.Duplicate")
                .WithMessage("A product with this SKU already exists.");
    }
}
```

Use when: the async check returns a `bool` (exists / doesn't exist).

### `CustomAsync` — full control over failures

Use when you need to add multiple errors or set error metadata (severity, state) dynamically:

```csharp
RuleFor(c => c.CategoryId)
    .CustomAsync(async (categoryId, ctx, ct) =>
    {
        var category = await db.Categories
            .FirstOrDefaultAsync(cat => cat.Id == categoryId, ct);

        if (category is null)
        {
            // Use ctx.PropertyName — FluentValidation resolves the correct path from
            // the RuleFor(c => c.CategoryId) selector (including collection-index paths).
            // Never use nameof(categoryId): that evaluates to "categoryId" (camelCase local
            // variable name), not the DTO property path "CategoryId".
            ctx.AddFailure(new ValidationFailure(ctx.PropertyName, "Category not found.")
            {
                ErrorCode = "Catalog.Product.CategoryId.NotFound",
                Severity = Severity.Error
            });
            return;
        }

        if (!category.IsActive)
        {
            ctx.AddFailure(new ValidationFailure(ctx.PropertyName, "Category is inactive.")
            {
                ErrorCode = "Catalog.Product.CategoryId.Inactive",
                Severity = Severity.Warning
            });
        }
    });
```

**Pipeline placement rule**: async validators that hit the DB must run inside the `ValidationBehavior` (already the case if you follow the pipeline). NEVER call `ValidateAsync` manually in a Handler.

## Conditional rules: `When` / `Unless`

> **Default is chain-wide, not single-rule.**
> A trailing `.When(pred)` defaults to `ApplyConditionTo.AllValidators`, meaning it applies
> to **every** validator earlier in the same `RuleFor` chain — not just the immediately
> preceding rule. This is FluentValidation's most common gotcha:
> ```csharp
> // WRONG: NotEmpty is ALSO skipped when Notes == null — almost never intended
> RuleFor(c => c.Notes).NotEmpty().MaximumLength(1000).When(c => c.Notes is not null);
> ```
> To scope the condition to one rule only, pass `ApplyConditionTo.CurrentValidator`:
> ```csharp
> RuleFor(c => c.Notes)
>     .NotEmpty()
>     .MaximumLength(1000)
>         .When(c => c.Notes is not null, ApplyConditionTo.CurrentValidator);
> ```

### Chain-wide condition (typical usage — condition governs the whole rule)

```csharp
RuleFor(c => c.DiscountCode)
    .NotEmpty()
        .WithErrorCode("Sales.Order.DiscountCode.Required")
        .WithMessage("Discount code is required when a discount type is set.")
    .When(c => c.DiscountType is not null); // applies to the whole chain (AllValidators default)

RuleFor(c => c.Price)
    .GreaterThan(0)
        .WithErrorCode("Sales.Order.Price.MustBePositive")
        .WithMessage("Price must be positive for non-discounted orders.")
    .Unless(c => c.IsDiscounted);
```

### Block scope — multiple rules under one condition

```csharp
When(c => c.IsDiscounted, () =>
{
    RuleFor(c => c.DiscountCode)
        .NotEmpty()
            .WithErrorCode("Sales.Order.DiscountCode.Required")
            .WithMessage("Discount code is required.");

    RuleFor(c => c.DiscountPercentage)
        .InclusiveBetween(1, 100)
            .WithErrorCode("Sales.Order.DiscountPercentage.OutOfRange")
            .WithMessage("Discount must be between 1% and 100%.");
});
```

### `RuleSet` — context-specific subsets

`RuleSet` groups rules that only fire when the caller requests them. Useful for Create vs Update scenarios or draft/publish flows where properties are required only at certain stages.

```csharp
internal sealed class ProductValidator : AbstractValidator<ProductCommand>
{
    public ProductValidator()
    {
        // Always runs
        RuleFor(p => p.Name)
            .NotEmpty()
                .WithErrorCode("Catalog.Product.Name.Empty")
                .WithMessage("Name is required.");

        // Only when explicitly requested (e.g. publishing)
        RuleSet("Publish", () =>
        {
            RuleFor(p => p.Description)
                .NotEmpty()
                    .WithErrorCode("Catalog.Product.Description.Empty")
                    .WithMessage("Description is required before publishing.");

            RuleFor(p => p.ImageUrl)
                .NotEmpty()
                    .WithErrorCode("Catalog.Product.ImageUrl.Empty")
                    .WithMessage("A product image is required before publishing.");
        });
    }
}
```

Invoke a named set from the ValidationBehavior or manually:

```csharp
var result = await validator.ValidateAsync(
    command,
    options => options.IncludeRuleSets("default", "Publish"),
    ct);
```

Use sparingly — having two validators (one per use case) is often clearer than one validator with multiple rule sets.

## Reusable custom rules as extension methods

When the same domain rule appears in 3+ validators, extract it to an `internal static` extension on `IRuleBuilder<T, TProp>`:

```csharp
// Application/Common/ValidationExtensions.cs
internal static class ValidationExtensions
{
    /// <summary>Validates that a string is a valid RFC 5321 email (format only).</summary>
    public static IRuleBuilderOptions<T, string> ValidEmail<T>(
        this IRuleBuilder<T, string> rule)
        => rule
            .NotEmpty()
                .WithErrorCode("Common.Email.Empty")
                .WithMessage("Email address is required.")
            .EmailAddress()
                .WithErrorCode("Common.Email.InvalidFormat")
                .WithMessage("Email address format is invalid.")
            .MaximumLength(320)
                .WithErrorCode("Common.Email.TooLong")
                .WithMessage("Email address cannot exceed 320 characters.");

    /// <summary>Fails if the date is in the future.</summary>
    public static IRuleBuilderOptions<T, DateTimeOffset> NotInFuture<T>(
        this IRuleBuilder<T, DateTimeOffset> rule,
        TimeProvider timeProvider)
        => rule
            .LessThanOrEqualTo(_ => timeProvider.GetUtcNow())
                .WithErrorCode("Common.Date.InFuture")
                .WithMessage("The date cannot be in the future.");
}

// Usage
RuleFor(c => c.ContactEmail).ValidEmail();
RuleFor(c => c.BirthDate).NotInFuture(timeProvider);
```

**When to extract**: rule appears in 3+ validators, or it encodes a domain rule that has a name (e.g. "valid reference format", "not in future"). Avoid premature extraction.

## Sharing rule sets with `Include`

`Include(otherValidator)` merges another validator's rules into the current one — all rules run as if written inline.

```csharp
internal sealed class BaseProductValidator : AbstractValidator<ProductCommand>
{
    protected BaseProductValidator()
    {
        RuleFor(p => p.Name).NotEmpty()
            .WithErrorCode("Catalog.Product.Name.Empty")
            .WithMessage("Name is required.");
    }
}

internal sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        Include(new BaseProductValidator());

        RuleFor(c => c.InitialStock)
            .GreaterThanOrEqualTo(0)
                .WithErrorCode("Catalog.Product.InitialStock.Negative")
                .WithMessage("Initial stock cannot be negative.");
    }
}
```

`Include` is a flat merge — not inheritance. It's appropriate when you have a shared "base contract" and distinct Command-specific rules on top.

**Prefer extension methods over `Include`** when the shared rules cover a PROPERTY (reusable predicate). Use `Include` when the shared rules cover the WHOLE message shape.

## Severity, custom error codes, and `WithState`

### Severity

Rules can produce `Error` (default), `Warning`, or `Info` failures. `Severity` is **metadata only** — FluentValidation reports all failures identically and `ValidationResult.IsValid` is `false` for any failure regardless of severity. Whether warnings stop the pipeline is entirely the `ValidationBehavior`'s decision, not FluentValidation's.

```csharp
RuleFor(c => c.PhoneNumber)
    .Matches(@"^\+?[0-9\s\-()]{7,20}$")
        .WithErrorCode("Common.Phone.InvalidFormat")
        .WithMessage("Phone number format looks unusual.")
        .WithSeverity(Severity.Warning);
```

**Current architecture default**: the `ValidationBehavior` treats ALL failures as pipeline-stopping errors regardless of severity. Only introduce `Severity.Warning` if the behavior is extended to pass warnings through to the caller.

### `WithState`

Attaches an arbitrary object to the failure — useful when downstream code (e.g. the behavior mapping errors to Problem Details) needs additional context without parsing the message string.

```csharp
RuleFor(c => c.Quantity)
    .GreaterThan(0)
        .WithErrorCode("Inventory.Item.Quantity.Invalid")
        .WithMessage("Quantity must be greater than zero.")
        .WithState(_ => new { Unit = "units", Min = 1 });
```

Access it in the failure handler:

```csharp
var state = failure.CustomState as dynamic;
```

Use `WithState` sparingly. Prefer structured error codes that carry the semantics; keep `WithState` for telemetry or UI hints that don't belong in the error code.
