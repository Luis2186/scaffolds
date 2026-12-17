# Command Validation in the Mediator Pipeline

How validators connect to the Mediator pipeline and what that means for how you write them.

## How the wiring actually works

The full pipeline behavior is documented in [vsa-cqrs/references/pipeline-behaviors.md](../../vsa-cqrs/references/pipeline-behaviors.md). Short version, for the validator author:

1. Controller calls `sender.Send(command, ct)`.
2. The Mediator pipeline invokes `LoggingBehavior`, then `ValidationBehavior`.
3. `ValidationBehavior` asks DI: "give me all `IValidator<CreateOrderCommand>`".
4. If DI returns an empty list, the behavior calls `next(...)` and the Handler runs.
5. If DI returns one (or more) validators, the behavior runs ALL of them in parallel, aggregates the failures, and:
   - If no failures: calls `next(...)`, Handler runs.
   - If failures: short-circuits with `Result.Failure(ValidationError(errors))`. Handler is NEVER called.
6. The Controller's `result.Match(...)` sees the `ValidationError` and maps it to a 400 ProblemDetails.

**Key consequence for you**: a Validator runs OR the Handler runs. Not both with the same input. A Handler can assume its input is shape-valid IF a Validator exists for that Command.

## Discovery: how does DI know about the validator

In the Host's `Program.cs`:

```csharp
services.AddValidatorsFromAssemblyContaining<MyApp.Modules.Sales.Application.AssemblyReference>();
```

This scans the Sales.Application assembly for any class implementing `IValidator<T>` and registers it. One line per module. The `AssemblyReference` is a public empty marker class — see [vsa-architecture/references/module-registration.md](../../vsa-architecture/references/module-registration.md).

Important: the registration is by ASSEMBLY, not per validator. As long as your validator is `IValidator<TCommand>` and lives in that assembly, it's wired up automatically.

## What you DON'T have to do

- ❌ `services.AddScoped<IValidator<CreateOrderCommand>, CreateOrderCommandValidator>()` — auto-registered.
- ❌ Call the validator inside the Controller.
- ❌ Call the validator inside the Handler.
- ❌ Add `[ValidateModel]` or similar attributes to the action.
- ❌ Configure `ApiBehaviorOptions` for each action.

The wiring is once-per-app, in the Host. After that, every Command + Validator pair Just Works.

## What you DO have to do

When adding a new Command that needs validation:

1. Create the `XCommand` (the message).
2. Create the `XCommandValidator` in the SAME folder as the Command.
3. Write the rules inside the validator's constructor.

That's it. The next time you send a Command, the validator runs.

## What if I want a Command WITHOUT validation

Don't create the validator. The ValidationBehavior asks for `IEnumerable<IValidator<TCommand>>`, finds nothing, and skips.

This is fine for trivial Commands (e.g. `MarkAsReadCommand(Guid Id)` — the only invariant is "Id not empty", and you might decide that's the Domain entity's job).

## How the Handler relies on validation having passed

A Handler can assume:

- Every property the Validator asserted `NotEmpty()` on is non-empty.
- Every string is within the `MaximumLength` it asserted.
- Every regex passed.
- Every async DB check passed at the moment the validation ran (caveat: race conditions for state that can change between validation and handler — see uniqueness below).

The Handler should NOT re-check what the Validator already enforced. Duplicating defenses adds noise.

## Race conditions: when the Handler must defend itself anyway

A Validator running an async DB check is a SNAPSHOT in time. By the time the Handler runs (milliseconds later), the world may have changed.

```csharp
// Validator's async rule
RuleFor(c => c.Reference)
    .MustAsync(async (cmd, reference, ct) =>
        !await db.Orders.AnyAsync(o =>
            o.CustomerId == CustomerId.From(cmd.CustomerId)
            && o.Reference == reference, ct))
    .WithErrorCode("Sales.Order.Reference.AlreadyTaken")
    .WithMessage("Reference already in use for this customer.");
```

This is best-effort. Two concurrent requests can BOTH pass this check and BOTH try to INSERT. The unique constraint in the DB will reject the second one with a `DbUpdateException`. The `DbUpdateExceptionHandler` (registered in the Host) maps that to a 409.

**The architecture**:
- **Validator**: optimizes the common case (fast 400 with clear error).
- **DB unique constraint**: enforces the invariant under race.
- **DbUpdateExceptionHandler**: translates the violation into a 409.
- **Handler**: doesn't need to re-check, but receives the exception.

For data that DOESN'T race (immutable lookup tables, IDs from settings), the validator alone is sufficient.

## Multiple validators for one Command

Possible (DI returns the collection, all run), but **avoid it**. One validator per Command is the convention. Compose rules inside that single validator via methods or extension rules.

## Validators on Queries

Less common but valid. A search Query with many filters benefits from validation:

```csharp
public sealed record SearchOrdersQuery(
    string? Reference,
    Guid? CustomerId,
    DateTimeOffset? CreatedAfter,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResponse<OrderResponse>>;

internal sealed class SearchOrdersQueryValidator : AbstractValidator<SearchOrdersQuery>
{
    public SearchOrdersQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThan(0)
            .WithErrorCode("Sales.Order.Search.Page.Invalid")
            .WithMessage("Page must be greater than zero.");

        RuleFor(q => q.PageSize).InclusiveBetween(1, 100)
            .WithErrorCode("Sales.Order.Search.PageSize.Invalid")
            .WithMessage("PageSize must be between 1 and 100.");
    }
}
```

For simple `GetByIdQuery(Guid Id)` Queries, skip the validator — let the Handler return `Result.Failure(NotFound)`.

## What the client sees on failure

The `ValidationError` carries a `IReadOnlyList<Error>`. The Controller's `error.ToProblem(...)` produces:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Bad Request",
  "status": 400,
  "detail": "One or more validation errors occurred.",
  "instance": "POST /api/v1/orders",
  "code": "Validation.MultipleErrors",
  "traceId": "...",
  "errors": [
    { "code": "Sales.Order.Reference.Empty", "description": "Reference is required." },
    { "code": "Sales.Order.CustomerId.NotFound", "description": "The specified customer does not exist." }
  ]
}
```

The `errors` array is what the client SHOULD parse — each entry has a stable `code` and a human `description`. The frontend can highlight specific fields by matching codes.

## Validating the Request DTO vs the Command

Validation lives on the **Command** (Application layer), NOT the Request (Presentation layer). Reasons:

1. The Command may carry fields the Request didn't (e.g. UserId from the JWT). Those still need validating.
2. The Controller is thin — no logic, including no validation calls.
3. The same Command might be issued from a different transport someday (background job, CLI). Validation should live where the contract is, not where the transport is.

So:

```
Request DTO  →  ToCommand()  →  Command  →  [ValidationBehavior runs IValidator<Command>]  →  Handler
```

Never the other way around.

## Localization

FluentValidation supports localization out of the box. The current convention is to keep messages in English and let the client translate using the stable `code`. If localization is required later:

```csharp
ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("es-AR");
```

For now, keep messages in English, codes in the `{Module}.{Aggregate}.{Property}.{Reason}` pattern.

## When NOT to use FluentValidation

If the rule is a Domain invariant (must hold ALWAYS, regardless of how the entity was constructed), put it in the Domain entity's factory or behavior method. The Validator validates INPUT to a use case. The Domain validates STATE.

Example:
- Validator: "Reference must be non-empty and ≤ 200 chars." (Input shape)
- Domain `Order.Create`: "Customer must exist." (State precondition)
- Domain `Order.Confirm`: "Status must be Draft." (State invariant)

If a rule appears in BOTH the validator and the Domain, choose the one that fails earlier and remove the other. Duplication rots.
