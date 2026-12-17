# Result to HTTP Mapping

Every handler returns `Result` or `Result<T>` (from `{RootNamespace}.SharedKernel`). Endpoints and controllers map these to HTTP responses via two shared extension classes. The mapping approach differs slightly per style.

## The contract (both styles)

- `Result.Success` → 2xx response built by the endpoint/controller (`Ok`, `NoContent`, `Created`, `TypedResults.Ok`, ...).
- `Result.Failure(Error)` → Problem Details response built by `error.ToProblem(...)`.

The endpoint/controller's only job is to wire success and failure functions into `result.Match(...)`.

## Style: Minimal APIs — `IResult` / `TypedResults`

```csharp
// Handle method returns IResult
private static async Task<IResult> Handle(
    [FromBody] CreateOrderRequest request,
    ISender sender,
    CancellationToken ct)
{
    Result<Guid> result = await sender.Send(request.ToCommand(), ct);

    return result.Match(
        onSuccess: id => TypedResults.Created($"/orders/{id}", new CreatedResource(id)),
        onFailure: e => e.ToProblem());
}
```

Match extensions for `IResult`:

```csharp
public static class ResultMinimalExtensions
{
    public static IResult Match(
        this Result result,
        Func<IResult> onSuccess,
        Func<Error, IResult> onFailure)
        => result.IsSuccess ? onSuccess() : onFailure(result.Error);

    public static IResult Match<TValue>(
        this Result<TValue> result,
        Func<TValue, IResult> onSuccess,
        Func<Error, IResult> onFailure)
        => result.IsSuccess ? onSuccess(result.Value) : onFailure(result.Error);
}
```

Always use `TypedResults.*` (compile-time typed, better OpenAPI) instead of `Results.*` (runtime-typed).

## Style: Controllers — `IActionResult` / `ActionResult<T>`

```csharp
// Controller action
public async Task<IActionResult> Create(
    [FromBody] CreateOrderRequest request,
    CancellationToken ct)
{
    Result<Guid> result = await sender.Send(request.ToCommand(), ct);

    return result.Match(
        onSuccess: id => CreatedAtAction(nameof(GetById), new { id }, new CreatedResource(id)),
        onFailure: error => error.ToProblem(HttpContext));
}
```

Match extensions for `IActionResult`:

```csharp
public static class ResultActionExtensions
{
    public static IActionResult Match(
        this Result result,
        Func<IActionResult> onSuccess,
        Func<Error, IActionResult> onFailure)
        => result.IsSuccess ? onSuccess() : onFailure(result.Error);

    public static IActionResult Match<TValue>(
        this Result<TValue> result,
        Func<TValue, IActionResult> onSuccess,
        Func<Error, IActionResult> onFailure)
        => result.IsSuccess ? onSuccess(result.Value) : onFailure(result.Error);

    public static TResult Match<TValue, TResult>(
        this Result<TValue> result,
        Func<TValue, TResult> onSuccess,
        Func<Error, TResult> onFailure)
        => result.IsSuccess ? onSuccess(result.Value) : onFailure(result.Error);
}
```

The third overload is the fully generic, symmetric form — both `onSuccess` and `onFailure` return the same `TResult`. Use it when both branches produce `ActionResult<T>` (e.g., `onSuccess: Ok` and `onFailure: error => error.ToProblem(HttpContext)`, where `ObjectResult` is implicitly convertible to `ActionResult<T>`).

## ToProblem — shared for both styles

### Minimal APIs version (returns `IResult`)

```csharp
public static IResult ToProblem(this Error error)
{
    var statusCode = MapStatusCode(error.Type);

    var details = new ProblemDetails
    {
        Status   = statusCode,
        Title    = TitleFor(error.Type),
        Type     = RfcLinkFor(error.Type),
        Detail   = error.Description
    };

    details.Extensions["code"] = error.Code;

    if (error is ValidationError validation)
    {
        details.Extensions["errors"] = validation.Errors
            .Select(e => new { e.Code, e.Description })
            .ToArray();
    }

    return TypedResults.Problem(details);
}
```

`traceId` and `instance` are added globally by the `CustomizeProblemDetails` callback in `AddProblemDetails(...)` (see [host-config](host-config.md)) — no need to set them per-call.

### Controllers version (returns `ObjectResult`)

```csharp
public static ObjectResult ToProblem(this Error error, HttpContext httpContext)
{
    var statusCode = MapStatusCode(error.Type);

    var problem = new ProblemDetails
    {
        Status   = statusCode,
        Title    = TitleFor(error.Type),
        Type     = RfcLinkFor(error.Type),
        Detail   = error.Description,
        Instance = $"{httpContext.Request.Method} {httpContext.Request.Path}"
    };

    problem.Extensions["code"]    = error.Code;
    problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

    if (error is ValidationError validation)
    {
        problem.Extensions["errors"] = validation.Errors
            .Select(e => new { e.Code, e.Description })
            .ToArray();
    }

    return new ObjectResult(problem)
    {
        StatusCode    = statusCode,
        ContentTypes  = { "application/problem+json" }
    };
}
```

### Shared status-code + title + RFC link mapping

```csharp
private static int MapStatusCode(ErrorType type) => type switch
{
    ErrorType.Validation   => StatusCodes.Status400BadRequest,
    ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
    ErrorType.Forbidden    => StatusCodes.Status403Forbidden,
    ErrorType.NotFound     => StatusCodes.Status404NotFound,
    ErrorType.Conflict     => StatusCodes.Status409Conflict,
    ErrorType.Problem      => StatusCodes.Status422UnprocessableEntity,
    ErrorType.RateLimited  => StatusCodes.Status429TooManyRequests,
    _                      => StatusCodes.Status500InternalServerError
};

private static string TitleFor(ErrorType type) => type switch
{
    ErrorType.Validation   => "Bad Request",
    ErrorType.Unauthorized => "Unauthorized",
    ErrorType.Forbidden    => "Forbidden",
    ErrorType.NotFound     => "Not Found",
    ErrorType.Conflict     => "Conflict",
    ErrorType.Problem      => "Unprocessable Entity",
    ErrorType.RateLimited  => "Too Many Requests",
    _                      => "Internal Server Error"
};

private static string RfcLinkFor(ErrorType type) => type switch
{
    ErrorType.Validation   => "https://tools.ietf.org/html/rfc9110#section-15.5.1",
    ErrorType.Unauthorized => "https://tools.ietf.org/html/rfc9110#section-15.5.2",
    ErrorType.Forbidden    => "https://tools.ietf.org/html/rfc9110#section-15.5.4",
    ErrorType.NotFound     => "https://tools.ietf.org/html/rfc9110#section-15.5.5",
    ErrorType.Conflict     => "https://tools.ietf.org/html/rfc9110#section-15.5.10",
    ErrorType.Problem      => "https://tools.ietf.org/html/rfc9110#section-15.5.21",
    ErrorType.RateLimited  => "https://tools.ietf.org/html/rfc6585#section-4",
    _                      => "https://tools.ietf.org/html/rfc9110#section-15.6.1"
};
```

## The Error shape

```csharp
public record Error(string Code, string Description, ErrorType Type);

public sealed record ValidationError(IReadOnlyList<Error> Errors)
    : Error("Validation.MultipleErrors", "One or more validation errors occurred.", ErrorType.Validation);
```

Each module defines a static `XErrors` class for typed errors:

```csharp
// {RootNamespace}.Modules.Sales.Domain/Orders/Errors/OrderErrors.cs
public static class OrderErrors
{
    public static Error NotFound(Guid id) =>
        new("Sales.Order.NotFound", $"Order '{id}' was not found.", ErrorType.NotFound);

    public static Error ReferenceAlreadyTaken(string reference) =>
        new("Sales.Order.ReferenceAlreadyTaken",
            $"Order reference '{reference}' is already in use for this customer.",
            ErrorType.Conflict);
}
```

Error codes follow `{Module}.{Aggregate}.{Reason}`. They are part of the public API contract — renaming is a breaking change.

## Why `traceId` and `instance`

- `instance` (HTTP method + path) makes Problem Details greppable in logs and tickets.
- `traceId` carries the OpenTelemetry trace identifier so support can correlate one error with structured logs.

These are wired once — either in `ToProblem(...)` (Controllers) or in `CustomizeProblemDetails` (Minimal + global) + the `IExceptionHandler` — so EVERY error response carries them.

## What NOT to do

- **Minimal APIs**: Don't use `Results.Ok` / `Results.Problem` — use `TypedResults.*` for compile-time safety.
- **Controllers**: Don't call `Results.Ok` or `Results.Problem` — those return `IResult` (Minimal API), not `IActionResult`.
- Don't `return BadRequest("oops")` — produces a non-Problem-Details response.
- Don't `throw` to signal a business failure — `Result.Failure(error)` is the convention.
- Don't catch handler exceptions in the endpoint/controller — let `IExceptionHandler` translate them globally.
