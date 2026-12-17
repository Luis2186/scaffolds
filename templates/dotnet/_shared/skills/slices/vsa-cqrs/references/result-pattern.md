# The Result Pattern

`Result` and `Result<T>` are the contract between Handlers and the rest of the system. They make success and failure **explicit in the signature**, and they make error handling impossible to forget.

## The types

```csharp
// Non-generic — for Commands that don't return a value
public readonly struct Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }   // valid only when IsFailure
}

// Generic — for Commands/Queries that return a value
public readonly struct Result<TValue>
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public TValue Value { get; }  // valid only when IsSuccess
    public Error Error { get; }   // valid only when IsFailure
}
```

Full implementations live in [assets/Result.template.cs](../assets/Result.template.cs).

## The Error record

```csharp
public record Error(string Code, string Description, ErrorType Type)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);
}

public enum ErrorType
{
    Failure,        // generic — avoid; prefer a specific type
    Validation,     // 400
    Unauthorized,   // 401
    Forbidden,      // 403
    NotFound,       // 404
    Conflict,       // 409
    Problem,        // 422 Unprocessable Entity
    RateLimited,    // 429
}

// Special-case for multi-error validation
public sealed record ValidationError(IReadOnlyList<Error> Errors)
    : Error("Validation.MultipleErrors",
            "One or more validation errors occurred.",
            ErrorType.Validation);
```

Full implementation in [assets/Error.template.cs](../assets/Error.template.cs).

### Why a `Code` AND a `Description`

- `Code` is **machine-readable**. Stable. Part of the API contract. Clients check `code === "Sales.Order.NotFound"`.
- `Description` is **human-readable**. Can be localized later. Not stable.

A renamed Code is a breaking API change. A renamed Description is not.

## Implicit conversions — use them

```csharp
// In SharedKernel — already defined in Result<T>
public static implicit operator Result<TValue>(TValue value) =>
    new(value, true, Error.None);

public static implicit operator Result<TValue>(Error error) =>
    new(default!, false, error);
```

This lets you write:

```csharp
// ❌ Verbose
return Result<Guid>.Success(order.Id.Value);
return Result<Guid>.Failure(OrderErrors.NotFound(id));

// ✅ Idiomatic — relies on the implicit conversions
return order.Id.Value;
return OrderErrors.NotFound(id);
```

Both work; the implicit form is the convention.

## How Handlers return Result

```csharp
public async ValueTask<Result<Guid>> Handle(
    CreateOrderCommand command,
    CancellationToken ct)
{
    // ❌ Don't:
    if (!exists)
        throw new CustomerNotFoundException(...);

    // ✅ Do:
    if (!exists)
        return CustomerErrors.NotFound(command.CustomerId);

    // ✅ Success path — implicit
    return order.Id.Value;
}
```

## How the Controller consumes Result

See [vsa-api/references/result-mapping](../../vsa-api/references/result-mapping.md). Short version:

```csharp
Result<Guid> result = await sender.Send(command, ct);

return result.Match(
    onSuccess: id => CreatedAtAction(...),
    onFailure: error => error.ToProblem(HttpContext));
```

`error.ToProblem(...)` maps `ErrorType` → HTTP status, builds a Problem Details response (RFC 9457), and adds `traceId` + `code` extensions. Defined in `vsa-api`.

## Errors per aggregate

Each aggregate exposes its errors as a `static class` in `Domain/{Aggregate}/Errors/`:

```csharp
public static class OrderErrors
{
    public static Error NotFound(Guid id) =>
        new("Sales.Order.NotFound",
            $"Order '{id}' was not found.",
            ErrorType.NotFound);

    public static Error ReferenceAlreadyTaken(string reference) =>
        new("Sales.Order.ReferenceAlreadyTaken",
            $"Reference '{reference}' is already used for this customer.",
            ErrorType.Conflict);

    public static Error InvalidStateForConfirm(string currentStatus) =>
        new("Sales.Order.InvalidStateForConfirm",
            $"Order in status '{currentStatus}' cannot be confirmed.",
            ErrorType.Problem);
}
```

Code naming pattern: **`{Module}.{Aggregate}.{Reason}`**. Examples:
- `Sales.Order.NotFound`
- `Sales.Order.ReferenceAlreadyTaken`
- `Inventory.Product.OutOfStock`
- `Identity.User.EmailAlreadyRegistered`

## Why not exceptions for business failures

| Concern | Exception | Result |
|---|---|---|
| Performance | Throwing + unwinding the stack is expensive. 5% of requests failing = real cost. | Just returns a struct. Negligible. |
| Visibility | The method signature lies (`Task<Guid>` — but it can fail 4 ways). | `Task<Result<Guid>>` makes failure explicit. |
| Composability | Try/catch hierarchies are noisy. | Pattern-match on `Result.Match(...)`. |
| Logs | Every business failure is a stack trace in the logs. Pollutes signal. | Failures are first-class data. Logged at info level when needed. |
| HTTP mapping | Custom exception → custom handler → status code. Indirect. | `error.Type` → status code. Direct. |

**Exceptions are still used for**:
- Unexpected failures: DB down, NullReference, code bug.
- Truly exceptional invariant violations in the Domain (e.g. `Order.Confirm()` called on already-confirmed Order — this should NEVER happen if Application validates first, so it's a programmer error, not a business failure).

The `IExceptionHandler` global (see [vsa-api/references/host-config](../../vsa-api/references/host-config.md)) translates any uncaught exception into a 500 ProblemDetails.

## Composing Results

When a Handler does multiple steps that each return a Result, prefer **early return** over LINQ-style chaining:

```csharp
// ✅ Readable
var customerResult = await GetCustomerAsync(command.CustomerId, ct);
if (customerResult.IsFailure) return customerResult.Error;
var customer = customerResult.Value;

var existsResult = await EnsureReferenceUniqueAsync(customer.Id, command.Reference, ct);
if (existsResult.IsFailure) return existsResult.Error;

// happy path continues...
```

If a slice grows enough that this pattern becomes noise, that's a hint to refactor into a Domain Service. Don't preemptively introduce monadic `Bind`/`Map` — they confuse readers who don't expect FP idioms in C#.

## Testing Result-returning code

Assertions become natural with AwesomeAssertions:

```csharp
result.IsSuccess.Should().BeTrue();
result.Value.Should().Be(expectedId);

// or on failure
result.IsFailure.Should().BeTrue();
result.Error.Code.Should().Be("Sales.Order.NotFound");
result.Error.Type.Should().Be(ErrorType.NotFound);
```

No `Assert.Throws<T>()` for business failures. Reserve `Should().Throw<T>()` for genuinely exceptional cases (Domain invariant violations, unexpected null).

## What lives in SharedKernel vs what lives per module

- **SharedKernel**: `Result`, `Result<T>`, `Error`, `ErrorType`, `ValidationError`, the `ICommand`/`IQuery`/`Handler` interfaces.
- **Module Domain**: `XErrors` static classes per aggregate.

The error CODE strings are owned by the module that produces them. The Error TYPE is shared infrastructure.
