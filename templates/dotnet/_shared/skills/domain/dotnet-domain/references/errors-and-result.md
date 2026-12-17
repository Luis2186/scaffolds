# Errors and Result Pattern

The Result pattern carries expected failures as data. Exceptions are reserved for programmer errors (broken preconditions, violated invariants). This page covers `Error`, `ErrorType`, `Result`, `Result<T>`, the `XErrors` static class convention, and how they flow from Domain through Application to the HTTP response.

## Primitives (in `SharedKernel`)

### `Error`

```csharp
// SharedKernel/Application/Error.cs
public sealed record Error(string Code, string Description, ErrorType Type)
{
    public static readonly Error None = new("None", string.Empty, ErrorType.None);

    public static implicit operator Result(Error error) => Result.Failure(error);
}

public enum ErrorType
{
    None,
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
    Forbidden,
    Problem,
    RateLimited,
    Failure
}
```

Two observations:
- `Error` is a record — equality by value lets two `OrderErrors.NotFound(id)` instances compare as equal.
- The implicit conversion to `Result` lets handlers `return OrderErrors.ReferenceAlreadyTaken(name);` instead of `return Result.Failure(OrderErrors.ReferenceAlreadyTaken(name));`.

### `Result` and `Result<T>`

```csharp
// SharedKernel/Application/Result.cs
public class Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    protected Result(bool isSuccess, Error error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, Error.None);
    public static Result Failure(Error error) => new(false, error);

    public static Result<TValue> Success<TValue>(TValue value) => new(value, true, Error.None);
    public static Result<TValue> Failure<TValue>(Error error) => new(default!, false, error);
}

public sealed class Result<TValue> : Result
{
    private readonly TValue _value;

    internal Result(TValue value, bool isSuccess, Error error) : base(isSuccess, error)
        => _value = value;

    public TValue Value => IsSuccess
        ? _value
        : throw new InvalidOperationException("Cannot access Value on a failed Result.");

    public static implicit operator Result<TValue>(TValue value) => Success(value);
    public static implicit operator Result<TValue>(Error error) => Failure<TValue>(error);
}
```

The two implicit conversions on `Result<TValue>` are what enable handlers to return a value or an error with the same `return` syntax:

```csharp
public async Task<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct)
{
    if (await ReferenceExists(command, ct))
        return OrderErrors.ReferenceAlreadyTaken(command.Reference);   // implicit Error → Result<Guid>

    var order = Order.Create(/* ... */);
    db.Orders.Add(order);
    await db.SaveChangesAsync(ct);

    return order.Id.Value;   // implicit Guid → Result<Guid>
}
```

## The `XErrors` static class convention

Every aggregate owns its `XErrors` static class:

```csharp
// Domain/Orders/Errors/OrderErrors.cs
namespace MyApp.Modules.Sales.Domain.Orders.Errors;

public static class OrderErrors
{
    public static Error NotFound(Guid id) => new(
        "Sales.Order.NotFound",
        $"Order '{id}' was not found.",
        ErrorType.NotFound);

    public static Error NotFound(OrderId id) => NotFound(id.Value);

    public static Error ReferenceAlreadyTaken(string reference) => new(
        "Sales.Order.ReferenceAlreadyTaken",
        $"Order reference '{reference}' is already in use for this customer.",
        ErrorType.Conflict);

    public static readonly Error CannotModifyConfirmedOrder = new(
        "Sales.Order.CannotModifyConfirmedOrder",
        "Confirmed orders cannot be modified.",
        ErrorType.Problem);
}
```

Conventions:
- File: `Domain/{Aggregate}/Errors/{Aggregate}Errors.cs`.
- Method/property naming: read as the error's identity (`NotFound`, `NameAlreadyTaken`).
- Code naming: `{Module}.{Aggregate}.{Reason}`. The code is part of the API contract; renaming is a breaking change.
- Description: human-readable, includes the offending value when useful.
- `ErrorType` drives the HTTP status mapping in `vsa-api` (see `vsa-api/references/result-mapping.md`).

## Domain vs Application errors

| Owns the error | Lives in |
|---|---|
| Business rule of the aggregate (`NameAlreadyTaken`, `CannotRenameWhileDeprecated`) | Domain — `Domain/{Aggregate}/Errors/`. Returned via `Result.Failure(...)` from handler. |
| Cross-aggregate orchestration error (`UserNotAuthorizedForOperation`) | Domain Service or its own `XOperationErrors` class in Application. |
| Validation (`Email.InvalidFormat`, `Name.TooLong`) | Domain VO's `XErrors` class. The VO `Create(...)` returns these. |
| Infrastructure (`DatabaseUnreachable`, `ExternalServiceTimeout`) | Application — `ApplicationErrors.cs` or per-integration error class. |

Domain has no business with database errors. Infrastructure has no business with domain rule errors. The boundary is clean.

## How errors flow

```
Domain entity            →  return Result.Failure(OrderErrors.ReferenceAlreadyTaken(...))
        ↓
Command Handler          →  pattern-matches Result, propagates
        ↓
Mediator pipeline        →  observes Result.Failure if any (logging behavior, audit behavior)
        ↓
Controller action        →  result.Match(onSuccess, onFailure: error => error.ToProblem(HttpContext))
        ↓
HTTP response            →  ProblemDetails with traceId, code, RFC type link
```

`ToProblem` is documented in `vsa-api/references/result-mapping.md`. It maps:

| `ErrorType` | HTTP status |
|---|---|
| Validation | 400 |
| Unauthorized | 401 |
| Forbidden | 403 |
| NotFound | 404 |
| Conflict | 409 |
| Problem | 422 |
| RateLimited | 429 |
| Failure / None | 500 |

## ValidationError (multi-error case)

When a single operation can fail with MULTIPLE validation errors, use `ValidationError`:

```csharp
public sealed record ValidationError(IReadOnlyList<Error> Errors) : Error(
    "Validation.MultipleErrors",
    "One or more validation errors occurred.",
    ErrorType.Validation);
```

Used by the FluentValidation pipeline behavior. The error's `Errors` collection surfaces in the Problem Details response under the `errors` extension.

## When to throw an exception (rare)

Exceptions remain valid for:
- Argument validation INSIDE entity behavior methods. The CALLER promised these would not happen.
  ```csharp
  public void Rename(string newName, DateTimeOffset now)
  {
      ArgumentException.ThrowIfNullOrWhiteSpace(newName);
      if (newName.Length > 200)
          throw new ArgumentOutOfRangeException(nameof(newName));
      // ...
  }
  ```
- Invariant violations the aggregate's state cannot represent.
- Genuinely exceptional infrastructure events (DB unreachable mid-transaction). The global `IExceptionHandler` translates these to 500.

Exceptions are NOT for:
- Expected business failures ("name taken", "not active"). Return `Result.Failure(...)`.
- Validation of user input. Return `Result.Failure(...)` from the handler or VO factory.

## What NOT to do

- ❌ Throw a domain exception type (`OrderReferenceTakenException`). Use `OrderErrors.ReferenceAlreadyTaken(name)` returned as `Result.Failure`.
- ❌ Return `null` to signal "not found". Return `Result.Failure(OrderErrors.NotFound(id))`.
- ❌ Bake the HTTP status code into the `Error`. The status is derived from `ErrorType` once, in `ToProblem`.
- ❌ Use a single global `Errors` static class. Each aggregate owns its own.
- ❌ Use `bool` returns from entity methods to signal failure (`bool TryDeactivate()`). Use `Result Deactivate()`.
- ❌ Allow `Error.Description` to leak internal details (stack traces, raw exception messages). The description is for the API consumer.
