# Endpoint Patterns — MVC Controllers

Authoritative CRUD examples for ASP.NET Core controllers in a modular monolith. All patterns assume:

- The Module is `Sales`. Substitute as needed.
- The Resource is `orders`. Substitute as needed.
- `ISender` is `Mediator.ISender` from the martinothamar/Mediator library (`using Mediator;`). `AddMediator()` registers it automatically — inject it directly in controllers. See vsa-cqrs mediator-setup.md.
- `Result<T>` and `ToProblem(...)` come from `{RootNamespace}.SharedKernel`.
- DTOs (`CreateOrderRequest`, `OrderResponse`, `UpdateOrderRequest`, `ListOrdersQueryParams`) live alongside the controller.

## Controller skeleton

```csharp
// File: src/Modules/Sales/{RootNamespace}.Modules.Sales.Presentation/Orders/OrdersController.cs
namespace {RootNamespace}.Modules.Sales.Presentation.Orders;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[Produces("application/json")]
public sealed class OrdersController(ISender sender) : ControllerBase
{
    // actions below
}
```

Notes:
- `[Authorize]` at controller level — actions opt out with `[AllowAnonymous]` when needed.
- `[Produces("application/json")]` documents the response content type once.
- `ISender` (not `IMediator`) — the send-only interface keeps controllers from publishing notifications directly. Inject `using Mediator;` at the top.

## Create (POST → 201)

```csharp
[HttpPost]
[ProducesResponseType<CreatedResource>(StatusCodes.Status201Created)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
public async Task<IActionResult> Create(
    [FromBody] CreateOrderRequest request,
    CancellationToken ct)
{
    var command = request.ToCommand();

    Result<Guid> result = await sender.Send(command, ct);

    return result.Match(
        onSuccess: id => CreatedAtAction(
            nameof(GetById),
            new { id, version = "1.0" },
            new CreatedResource(id)),
        onFailure: error => error.ToProblem(HttpContext));
}
```

```csharp
// Request DTO + mapping (same folder)
public sealed record CreateOrderRequest(
    Guid CustomerId,
    string Reference,
    string? Notes);

internal static class CreateOrderRequestMapping
{
    public static CreateOrderCommand ToCommand(this CreateOrderRequest r) =>
        new(r.CustomerId, r.Reference, r.Notes);
}
```

`CreatedResource` is a SharedKernel record: `public sealed record CreatedResource(Guid Id);`.

## Get by ID (GET → 200)

```csharp
[HttpGet("{id:guid}")]
[ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public async Task<ActionResult<OrderResponse>> GetById(
    [FromRoute] Guid id,
    CancellationToken ct)
{
    var query = new GetOrderQuery(id);

    Result<OrderResponse> result = await sender.Send(query, ct);

    return result.Match<OrderResponse, ActionResult<OrderResponse>>(
        onSuccess: Ok,
        onFailure: error => error.ToProblem(HttpContext));
}
```

`ActionResult<T>` improves OpenAPI inference vs raw `IActionResult` for success types.

## Update (PUT → 204)

```csharp
[HttpPut("{id:guid}")]
[ProducesResponseType(StatusCodes.Status204NoContent)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public async Task<IActionResult> Update(
    [FromRoute] Guid id,
    [FromBody] UpdateOrderRequest request,
    CancellationToken ct)
{
    var command = request.ToCommand(id);

    Result result = await sender.Send(command, ct);

    return result.Match(
        onSuccess: () => NoContent(),
        onFailure: error => error.ToProblem(HttpContext));
}
```

Notice: `UpdateOrderRequest.ToCommand(id)` injects the route-level identifier into the Command — Request DTOs from the wire NEVER include identifiers from the URL.

## Delete (DELETE → 204)

```csharp
[HttpDelete("{id:guid}")]
[Authorize(Policy = "OrdersAdmin")]
[ProducesResponseType(StatusCodes.Status204NoContent)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public async Task<IActionResult> Delete(
    [FromRoute] Guid id,
    CancellationToken ct)
{
    var command = new DeleteOrderCommand(id);

    Result result = await sender.Send(command, ct);

    return result.Match(
        onSuccess: () => NoContent(),
        onFailure: error => error.ToProblem(HttpContext));
}
```

If the underlying entity is soft-deletable, use a domain-specific verb in the route or method (e.g. `Cancel`) instead of `DELETE` — `DELETE` should be reserved for true removals.

## List with pagination (GET → 200)

```csharp
[HttpGet]
[ProducesResponseType<PagedResponse<OrderResponse>>(StatusCodes.Status200OK)]
public async Task<ActionResult<PagedResponse<OrderResponse>>> List(
    [AsParameters] ListOrdersQueryParams parameters,
    CancellationToken ct)
{
    var query = parameters.ToQuery();

    Result<PagedResponse<OrderResponse>> result = await sender.Send(query, ct);

    return result.Match<PagedResponse<OrderResponse>, ActionResult<PagedResponse<OrderResponse>>>(
        onSuccess: Ok,
        onFailure: error => error.ToProblem(HttpContext));
}
```

```csharp
public sealed record ListOrdersQueryParams(
    Guid? CustomerId = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20);

internal static class ListOrdersQueryParamsMapping
{
    public static ListOrdersQuery ToQuery(this ListOrdersQueryParams p) =>
        new(p.CustomerId, p.Search, p.Page, p.PageSize);
}
```

```csharp
// SharedKernel
public sealed record PagedResponse<T>(
    IReadOnlyCollection<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public bool HasNextPage => Page * PageSize < TotalCount;
    public bool HasPreviousPage => Page > 1;
}
```

## Auth and policies

```csharp
// Controller-level — applies to every action unless overridden
[Authorize]
public sealed class OrdersController(...) : ControllerBase { /* ... */ }

// Specific policy on an action
[HttpDelete("{id:guid}")]
[Authorize(Policy = "OrdersAdmin")]
public async Task<IActionResult> Delete(...) { /* ... */ }

// Bypass auth on a single action
[HttpGet("public-info")]
[AllowAnonymous]
public IActionResult PublicInfo() { /* ... */ }
```

Policy names live in a `{RootNamespace}.SharedKernel.Authorization.Policies` static class so they survive renames safely:

```csharp
public static class Policies
{
    public const string OrdersAdmin  = "OrdersAdmin";
    public const string OrdersWriter = "OrdersWriter";
    public const string OrdersReader = "OrdersReader";
    public const string ServiceAccount = "ServiceAccount";
}
```

## CancellationToken propagation

Every action accepts `CancellationToken` as the LAST parameter and forwards it to `sender.Send(...)`. ASP.NET Core injects `HttpContext.RequestAborted` automatically — no `[FromServices]` needed.

```csharp
public async Task<IActionResult> Action(..., CancellationToken ct) { ... }
```

Missing `CancellationToken` is a build error via the analyzer `CA2016` (configured in `.editorconfig`).

## What does NOT belong in a controller

- Reading the request body twice. Bind once with `[FromBody]` and pass forward.
- Calling `db.Orders.Where(...)` — that's a query handler's job.
- Catching exceptions and converting them to errors — use `IExceptionHandler` and `Result.Failure(...)`.
- Conditional branching on Result internals — always use `result.Match(...)`.
- Logging — handlers and the pipeline log; controllers just respond.
- Validation logic — lives in `ValidationBehavior` via `vsa-cqrs`. The `[ApiController]` auto-400 is disabled via `SuppressModelStateInvalidFilter = true`.
