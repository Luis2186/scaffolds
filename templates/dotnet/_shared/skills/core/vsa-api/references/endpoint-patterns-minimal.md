# Endpoint Patterns — Minimal APIs

Authoritative patterns for ASP.NET Core Minimal API endpoints in a modular monolith using Vertical Slice Architecture. All patterns assume:

- The Module is `Sales`. Substitute as needed.
- The Feature/slice is `CreateOrder`. Substitute as needed.
- `ISender` is `Mediator.ISender` from the martinothamar/Mediator library (`using Mediator;`). `AddMediator()` registers it automatically — inject it as a handler parameter. See vsa-cqrs mediator-setup.md.
- `Result<T>` and `ToProblem(...)` come from `{RootNamespace}.SharedKernel`.
- DTOs (`CreateOrderRequest`, `OrderResponse`) live alongside the endpoint file.

## IApiEndpoint interface

Define once in SharedKernel or a shared infrastructure project:

```csharp
// {RootNamespace}.SharedKernel/Endpoints/IApiEndpoint.cs
public interface IApiEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}
```

This interface is the only seam between the auto-registration infrastructure and each slice's endpoint class. It takes `IEndpointRouteBuilder` (not `WebApplication`) so it works with versioned route groups.

## Slice layout

Each feature lives in its own folder:

```
Features/
└── CreateOrder/
    ├── CreateOrder.Endpoint.cs    ← IApiEndpoint + Request DTO + mapping
    ├── CreateOrder.Handler.cs     ← Command + Handler (see vsa-cqrs skill)
    └── CreateOrder.Validator.cs   ← AbstractValidator<CreateOrderRequest> (optional)
```

## Endpoint file (full example)

```csharp
// File: src/Modules/Sales/{RootNamespace}.Modules.Sales.Presentation/Features/CreateOrder/CreateOrder.Endpoint.cs
namespace {RootNamespace}.Modules.Sales.Presentation.Features.CreateOrder;

public sealed record CreateOrderRequest(
    Guid CustomerId,
    string Reference,
    string? Notes);

internal static class CreateOrderRequestMapping
{
    public static CreateOrderCommand ToCommand(this CreateOrderRequest r) =>
        new(r.CustomerId, r.Reference, r.Notes);
}

public sealed class CreateOrderEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/orders", Handle)
            .WithName("CreateOrder")
            .WithTags("Orders")
            .Produces<CreatedResource>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(Policies.OrdersWriter);
    }

    private static async Task<IResult> Handle(
        [FromBody] CreateOrderRequest request,
        ISender sender,
        CancellationToken ct)
    {
        var command = request.ToCommand();

        Result<Guid> result = await sender.Send(command, ct);

        return result.Match(
            onSuccess: id => TypedResults.Created($"/orders/{id}", new CreatedResource(id)),
            onFailure: e => e.ToProblem());
    }
}
```

Key points:
- The handler method is `private static` — no instance state, explicit dependencies via DI parameter injection.
- `ISender` and `CancellationToken` are injected as handler parameters by the framework. No `[FromServices]` needed — ASP.NET Core resolves them automatically.
- `CancellationToken` is always the LAST parameter.
- `TypedResults.*` is used instead of `Results.*` for compile-time type safety and better OpenAPI inference.
- `.WithName(...)` is required for `Results.Created(...)` or `CreatedAtRoute(...)` to build the Location header correctly.

## GET by ID (200 / 404)

```csharp
public sealed class GetOrderByIdEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/orders/{id:guid}", Handle)
            .WithName("GetOrderById")
            .WithTags("Orders")
            .Produces<OrderResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Policies.OrdersReader);
    }

    private static async Task<IResult> Handle(
        [FromRoute] Guid id,
        ISender sender,
        CancellationToken ct)
    {
        var query = new GetOrderQuery(id);

        Result<OrderResponse> result = await sender.Send(query, ct);

        return result.Match(
            onSuccess: TypedResults.Ok,
            onFailure: e => e.ToProblem());
    }
}
```

## PUT (204 / 400 / 404)

```csharp
public sealed class UpdateOrderEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("/orders/{id:guid}", Handle)
            .WithName("UpdateOrder")
            .WithTags("Orders")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Policies.OrdersWriter);
    }

    private static async Task<IResult> Handle(
        [FromRoute] Guid id,
        [FromBody] UpdateOrderRequest request,
        ISender sender,
        CancellationToken ct)
    {
        var command = request.ToCommand(id);

        Result result = await sender.Send(command, ct);

        return result.Match(
            onSuccess: TypedResults.NoContent,
            onFailure: e => e.ToProblem());
    }
}
```

Note: `request.ToCommand(id)` injects the route identifier. Request DTOs from the body NEVER include identifiers present in the URL.

## DELETE (204 / 404)

```csharp
public sealed class DeleteOrderEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("/orders/{id:guid}", Handle)
            .WithName("DeleteOrder")
            .WithTags("Orders")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Policies.OrdersAdmin);
    }

    private static async Task<IResult> Handle(
        [FromRoute] Guid id,
        ISender sender,
        CancellationToken ct)
    {
        var command = new DeleteOrderCommand(id);

        Result result = await sender.Send(command, ct);

        return result.Match(
            onSuccess: TypedResults.NoContent,
            onFailure: e => e.ToProblem());
    }
}
```

## GET list with pagination (200)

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

public sealed class ListOrdersEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/orders", Handle)
            .WithName("ListOrders")
            .WithTags("Orders")
            .Produces<PagedResponse<OrderResponse>>(StatusCodes.Status200OK)
            .RequireAuthorization(Policies.OrdersReader);
    }

    private static async Task<IResult> Handle(
        [AsParameters] ListOrdersQueryParams parameters,
        ISender sender,
        CancellationToken ct)
    {
        var query = parameters.ToQuery();

        Result<PagedResponse<OrderResponse>> result = await sender.Send(query, ct);

        return result.Match(
            onSuccess: TypedResults.Ok,
            onFailure: e => e.ToProblem());
    }
}
```

`[AsParameters]` binds the record properties from the query string without needing `[FromQuery]` on each property.

## Auto-registration infrastructure

Define once in SharedKernel or a shared infrastructure project. Scans the module assembly, registers all `IApiEndpoint` implementations as transient, and maps them onto a versioned route group:

```csharp
// {RootNamespace}.SharedKernel/Endpoints/EndpointExtensions.cs
public static class EndpointExtensions
{
    /// <summary>
    /// Scans the assembly containing <typeparamref name="TMarker"/> for IApiEndpoint
    /// implementations and registers them as transient services.
    /// Call once per module in Add{Module}Presentation().
    /// </summary>
    public static IServiceCollection RegisterApiEndpointsFromAssemblyContaining<TMarker>(
        this IServiceCollection services)
    {
        var assembly = typeof(TMarker).Assembly;

        var endpointTypes = assembly.GetTypes()
            .Where(t => t.IsAssignableTo(typeof(IApiEndpoint))
                && t is { IsClass: true, IsAbstract: false, IsInterface: false });

        var descriptors = endpointTypes
            .Select(type => ServiceDescriptor.Transient(typeof(IApiEndpoint), type))
            .ToArray();

        services.TryAddEnumerable(descriptors);
        return services;
    }

    /// <summary>
    /// Resolves all registered IApiEndpoint instances and calls MapEndpoint on the
    /// provided route builder (typically a versioned route group).
    /// Call once in Program.cs after app.Build().
    /// </summary>
    public static IEndpointRouteBuilder MapApiEndpoints(
        this IEndpointRouteBuilder app)
    {
        var endpoints = app.ServiceProvider
            .GetRequiredService<IEnumerable<IApiEndpoint>>();

        foreach (var endpoint in endpoints)
        {
            endpoint.MapEndpoint(app);
        }

        return app;
    }
}
```

### Versioned route groups (Program.cs)

```csharp
// {RootNamespace}.Host/Program.cs  (excerpt — after app.Build())
using Asp.Versioning;

// Create a versioned route group per API version.
// All IApiEndpoint.MapEndpoint calls are relative to this group.
var v1 = app.NewVersionedApi()
             .MapGroup("/api/v{version:apiVersion}")
             .HasApiVersion(new ApiVersion(1, 0));

v1.MapApiEndpoints();  // maps all registered endpoints onto /api/v1/...

// For v2 (when needed):
// var v2 = app.NewVersionedApi()
//              .MapGroup("/api/v{version:apiVersion}")
//              .HasApiVersion(new ApiVersion(2, 0));
// v2.MapApiEndpoints();
```

Module registration:

```csharp
// {RootNamespace}.Modules.Sales.Presentation/SalesPresentationExtensions.cs
public static IServiceCollection AddSalesPresentation(this IServiceCollection services)
{
    services.RegisterApiEndpointsFromAssemblyContaining<SalesPresentationMarker>();
    return services;
}

// In Program.cs:
builder.Services.AddSalesPresentation();
```

## Auth and policies

Named policies are the only authorization mechanism. Register in Host, use in endpoints:

```csharp
// Named policy constants (SharedKernel)
public static class Policies
{
    public const string OrdersAdmin  = "OrdersAdmin";
    public const string OrdersWriter = "OrdersWriter";
    public const string OrdersReader = "OrdersReader";
    public const string ServiceAccount = "ServiceAccount";
}

// Endpoint usage
app.MapPost("/orders", Handle)
    .RequireAuthorization(Policies.OrdersWriter);

// Public endpoint — opt out explicitly
app.MapGet("/orders/status-reference", Handle)
    .AllowAnonymous();
```

## CancellationToken propagation

Every handler method accepts `CancellationToken` as the LAST parameter. ASP.NET Core injects `HttpContext.RequestAborted` automatically — no `[FromServices]` or `[FromCancellationToken]` attribute needed.

```csharp
private static async Task<IResult> Handle(
    [FromBody] CreateOrderRequest request,
    ISender sender,
    CancellationToken ct)   // always last
{
    return (await sender.Send(request.ToCommand(), ct))
        .Match(onSuccess: ..., onFailure: e => e.ToProblem());
}
```

## What does NOT belong in a Minimal API endpoint

- Business logic or domain rules — those belong in the Command/Query handler.
- Database access — controllers/endpoints depend only on `ISender`.
- `try`/`catch` blocks — let `IExceptionHandler` translate exceptions globally.
- Conditional branching on `Result` internals — always use `result.Match(...)`.
- Logging — handlers and the pipeline log; endpoints just route and respond.
- Validation logic — lives in `ValidationBehavior` via `vsa-cqrs`. Do not call `validator.Validate(...)` in the endpoint.
