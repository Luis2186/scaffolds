# Anti-Patterns

Validation mistakes that look reasonable until you understand the cost.

## Calling the validator manually

```csharp
[HttpPost]
public async Task<IActionResult> Create([FromBody] CreateOrderRequest request, CancellationToken ct)
{
    // ❌
    var validator = new CreateOrderCommandValidator();
    var result = validator.Validate(request.ToCommand());
    if (!result.IsValid)
        return BadRequest(result.Errors);

    var command = request.ToCommand();
    var sendResult = await sender.Send(command, ct);
    // ...
}
```

Reasons it's wrong:
- Bypasses DI — the validator can't inject DbContext for async checks.
- Duplicates what the ValidationBehavior already does (validation will run TWICE).
- Couples the Controller to the validator's concrete type.
- Different actions handle errors differently (inconsistency).

Correct: instantiate NEVER. The behavior runs it.

## Calling the validator inside the Handler

```csharp
public async ValueTask<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct)
{
    // ❌
    var validator = new CreateOrderCommandValidator(_db);
    var result = await validator.ValidateAsync(command, ct);
    if (!result.IsValid)
        return new ValidationError(result.Errors.Select(...).ToList());

    // ... rest of the handler
}
```

Same reasons — duplicates the pipeline. The Handler should assume validation already ran.

## `[ApiController]` auto-400 enabled with FluentValidation

```csharp
// ❌ in Program.cs
builder.Services.AddControllers();  // SuppressModelStateInvalidFilter is NOT set
```

Result: ASP.NET Core returns its own 400 with a `ModelStateDictionary` shape that's INCOMPATIBLE with our ProblemDetails contract. The client sees two different 400 envelopes depending on which check fired first.

Correct:

```csharp
builder.Services
    .AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressModelStateInvalidFilter = true;
    });
```

## Validators making cross-message decisions

```csharp
internal sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator(IHttpContextAccessor httpContext)
    {
        // ❌ Reading from HttpContext to apply different rules per tenant
        var tenant = httpContext.HttpContext?.User.FindFirstValue("tenant_id");
        if (tenant == "premium")
            RuleFor(c => c.Notes).MaximumLength(5000);
        else
            RuleFor(c => c.Notes).MaximumLength(1000);
    }
}
```

Reasons it's wrong:
- Validators are reused across requests (one instance can be reused depending on lifetime). Constructor decisions are cached.
- HttpContext access in the Application layer leaks Presentation concerns.

Correct: the rule applies to the Command shape uniformly. Tenant-specific limits are a business rule that lives in the Domain or in the Handler reading from `IOptions<TenantPolicy>`.

## Rules without an error code

```csharp
RuleFor(c => c.Reference).NotEmpty();
// ❌ no WithErrorCode, no WithMessage
```

Reasons it's wrong:
- The default code is generic ("NotEmptyValidator") — not stable, not domain-meaningful.
- The default message ("'Reference' must not be empty.") works but doesn't carry the project's vocabulary.
- The frontend can't reliably react to specific errors without a stable code.

Correct: always pair the rule with `WithErrorCode("...")` and `WithMessage("...")`.

## Async rules calling `.Result` or `.Wait()`

```csharp
RuleFor(c => c.CustomerId).Must(id =>
    db.Customers.AnyAsync(c => c.Id == id).Result);   // ❌ blocking on async
```

Reasons it's wrong:
- Blocking on a Task in ASP.NET Core risks thread-pool exhaustion AND occasional deadlocks (less than in classic ASP.NET, but still possible).
- Skips cancellation propagation.
- Goes through DI synchronously which fights the framework's async story.

Correct: use `MustAsync` with the `CancellationToken` parameter.

```csharp
RuleFor(c => c.CustomerId).MustAsync(async (id, ct) =>
    await db.Customers.AnyAsync(c => c.Id == id, ct))
    .WithErrorCode("...").WithMessage("...");
```

## Validators duplicating Domain invariants

```csharp
// ❌ Validator
RuleFor(c => c.Status).NotEqual(OrderStatus.Confirmed)
    .When(c => c.Action == OrderAction.Confirm);

// Domain
public void Confirm(...)
{
    if (Status != OrderStatus.Draft)
        throw new InvalidOperationException("Only draft orders can be confirmed.");
}
```

Reasons it's wrong:
- Two places to keep in sync. They drift.
- The Validator runs ON INPUT. The Domain runs ON STATE. The input may say "Draft" but the persisted state is "Confirmed" — the validator passes, the domain throws.

Correct: the Domain wins. Remove the redundant validator rule. If you want UX-friendly errors, do the state check in the Handler:

```csharp
var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
if (order is null) return OrderErrors.NotFound(...);
if (order.Status != OrderStatus.Draft) return OrderErrors.InvalidStateForConfirm(order.Status.ToString());

order.Confirm(timeProvider.GetUtcNow());
```

The Validator validates SHAPE. The Handler validates STATE (against the DB). The Domain enforces INVARIANTS (no matter how it got there).

## Validators that perform mutations

```csharp
RuleFor(c => c.CustomerId).MustAsync(async (id, ct) =>
{
    var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
    if (customer is null) return false;
    customer.LastValidatedAt = DateTimeOffset.UtcNow;   // ❌ mutation
    await db.SaveChangesAsync(ct);                       // ❌ persistence
    return true;
});
```

Validators are read-only. Side effects belong in Handlers, in domain events, or in pipeline behaviors that are explicitly mutating (e.g. an AuditBehavior).

## One validator validating multiple message types

```csharp
internal sealed class OrderValidator
    : AbstractValidator<CreateOrderCommand>,
      AbstractValidator<UpdateOrderCommand>   // ❌ multiple bases
{
}
```

`AbstractValidator<T>` is a class, not an interface — multiple inheritance is impossible AND it's a sign you're trying to share state. Each Command gets its own Validator class. Share rules via extension methods.

## Magic strings in validators

```csharp
.WithErrorCode("Validation.Order.Reference.TooLong")   // ❌ literal in 17 places
```

When the codes are referenced from tests, OpenAPI examples, or the frontend, the literal becomes a brittle contract. Extract:

```csharp
public static class ValidationErrorCodes
{
    public const string OrderReferenceEmpty = "Sales.Order.Reference.Empty";
    public const string OrderReferenceTooLong = "Sales.Order.Reference.TooLong";
}

// In the validator
.WithErrorCode(ValidationErrorCodes.OrderReferenceTooLong)
```

Optional — only when the code is referenced from many places. For codes used only in the validator + the architecture test, a literal is fine.

## Testing only the happy path

```csharp
[Fact]
public void Validator_Passes_For_Valid_Input()
{
    var validator = new CreateOrderCommandValidator();
    var command = new CreateOrderCommand(Guid.NewGuid(), "ORD-001", null);
    var result = validator.TestValidate(command);
    result.ShouldNotHaveAnyValidationErrors();
}
```

The happy path is the LEAST informative test. Validators exist to reject bad input — the test suite should prove they reject what they're supposed to:

```csharp
[Theory]
[InlineData("")]
[InlineData("   ")]
public void Validator_Rejects_Empty_Reference(string value)
{
    var validator = new CreateOrderCommandValidator();
    var command = new CreateOrderCommand(Guid.NewGuid(), value, null);
    var result = validator.TestValidate(command);
    result.ShouldHaveValidationErrorFor(c => c.Reference)
        .WithErrorCode("Sales.Order.Reference.Empty");
}
```

One test per rule, asserting the error code (NOT the message — codes are stable, messages drift).

## Options without `ValidateOnStart`

```csharp
services.AddOptions<SalesOptions>()
    .Bind(configuration.GetSection("Sales"));
// ❌ no ValidateOnStart
```

The validator runs LAZILY on first injection. If a path never touches the option, the validation never runs. The app boots successfully with broken config.

Always:

```csharp
services.AddOptions<SalesOptions>()
    .Bind(configuration.GetSection("Sales"))
    .ValidateOnStart();
```

## Using the .NET 10 built-in validation alongside FluentValidation

The .NET 10 built-in (`builder.Services.AddValidation()`) is great for Minimal APIs but conflicts with the pipeline behavior model:
- Two systems racing to return 400 with different envelopes.
- Confused logs (built-in logs the failure, behavior logs another).
- DataAnnotations attributes on the Request DTO duplicate FluentValidation rules.

Pick ONE. For a project with Controllers + Mediator + VSA, it's FluentValidation 12.x. The built-in is ONLY for Minimal API projects.
