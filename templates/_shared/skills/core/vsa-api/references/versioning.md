# API Versioning and Deprecation

Version every endpoint from day 1. Even v1 endpoints carry the version explicitly in the URL — there is no "unversioned" surface to migrate later.

## Packages

### Minimal APIs

```xml
<PackageReference Include="Asp.Versioning.Http" />
```

### MVC Controllers

```xml
<PackageReference Include="Asp.Versioning.Mvc" />
<PackageReference Include="Asp.Versioning.Mvc.ApiExplorer" />
```

`Asp.Versioning.*` is the actively maintained successor to the deprecated `Microsoft.AspNetCore.Mvc.Versioning`. Do NOT mix them.

## Host wireup

### Minimal APIs

```csharp
// {RootNamespace}.Host/Program.cs
using Asp.Versioning;

builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion                  = new ApiVersion(1, 0);
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions                  = true;
        options.ApiVersionReader                   = new UrlSegmentApiVersionReader();
    });

// After app.Build():
// Create a versioned route group per API version.
// All IApiEndpoint.MapEndpoint calls register routes relative to this group.
var v1 = app.NewVersionedApi()
             .MapGroup("/api/v{version:apiVersion}")
             .HasApiVersion(new ApiVersion(1, 0));

v1.MapApiEndpoints();  // resolves all IApiEndpoint registrations
```

### MVC Controllers

```csharp
// {RootNamespace}.Host/Program.cs
using Asp.Versioning;
using Asp.Versioning.ApiExplorer;

builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion                  = new ApiVersion(1, 0);
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions                  = true;
        options.ApiVersionReader                   = new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat          = "'v'VVV";
        options.SubstituteApiVersionInUrl = true;
    });
```

What each option does (both styles):
- `DefaultApiVersion` — fallback when none is specified.
- `AssumeDefaultVersionWhenUnspecified` — required so the router picks up undecorated routes during startup.
- `ReportApiVersions` — emits `api-supported-versions` and `api-deprecated-versions` HTTP headers.
- `ApiVersionReader = UrlSegmentApiVersionReader` — only the URL segment is honored. Header-based versioning is intentionally disabled.
- `AddApiExplorer.GroupNameFormat = "'v'VVV"` (Controllers only) — produces groups `v1`, `v2`, `v2.1` for OpenAPI.
- `SubstituteApiVersionInUrl = true` (Controllers only) — OpenAPI shows concrete URLs with the version baked in.

## Endpoint / controller decoration

### Minimal APIs

Version is applied to the route group, not individual endpoints. Each `IApiEndpoint.MapEndpoint` implementation registers routes relative to the versioned group passed to it:

```csharp
// The endpoint itself has no version attribute — the group carries it.
public sealed class CreateOrderEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/orders", Handle)
            .WithName("CreateOrder")
            .WithTags("Orders")
            .Produces<CreatedResource>(StatusCodes.Status201Created);
        // Route resolves to /api/v1/orders when mapped on the v1 group
    }
}
```

For a v2 endpoint that lives alongside v1 endpoints:

```csharp
// Program.cs
var v2 = app.NewVersionedApi()
             .MapGroup("/api/v{version:apiVersion}")
             .HasApiVersion(new ApiVersion(2, 0));

v2.MapApiEndpoints();  // re-maps all endpoints; v2-only ones register their own routes
```

To exclude a specific endpoint from a version, check the API version in `MapEndpoint`:

```csharp
public void MapEndpoint(IEndpointRouteBuilder app)
{
    // Only expose on v2+ by not registering on v1 groups
    app.MapGet("/orders/{id:guid}/extended", Handle)
        .WithName("GetOrderExtended")
        .HasApiVersion(new ApiVersion(2, 0));
}
```

### MVC Controllers

```csharp
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/[controller]")]
public sealed class OrdersController(ISender sender) : ControllerBase { /* ... */ }
```

The route constraint `{version:apiVersion}` is registered automatically by `Asp.Versioning.Mvc`. Routes like `/api/v1/orders` and `/api/v1.5/orders` are valid; `/api/v9/orders` returns 404.

## Adding a second version

### Minimal APIs

Create new endpoint classes for v2 features. Register them on the v2 route group. v1 endpoints continue to work unchanged on the v1 group.

```csharp
// v2-only endpoint — registers itself only on the v2 group
public sealed class GetOrderExtendedEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/orders/{id:guid}/extended", Handle)
            .WithName("GetOrderExtended")
            .WithTags("Orders")
            .HasApiVersion(new ApiVersion(2, 0));
    }
}
```

### MVC Controllers

Introduce a new controller class for v2 instead of mutating v1:

```csharp
// Old controller — explicitly deprecated
[ApiController]
[ApiVersion(1.0, Deprecated = true)]
[Route("api/v{version:apiVersion}/orders")]
public sealed class OrdersV1Controller(ISender sender) : ControllerBase { /* v1 actions — frozen */ }

// New controller
[ApiController]
[ApiVersion(2.0)]
[Route("api/v{version:apiVersion}/orders")]
public sealed class OrdersV2Controller(ISender sender) : ControllerBase { /* v2 actions */ }
```

Both controllers live in the same `Presentation/Orders/` folder. v1 actions stay frozen — bug fixes still happen, contract changes do not.

When v1 is deprecated, every v1 response automatically gets:

```
api-deprecated-versions: 1.0
api-supported-versions: 1.0, 2.0
```

## Breaking vs non-breaking changes

**Major version bump required:**
- Removing or renaming a field in a Response DTO.
- Changing the type of an existing field.
- Removing an endpoint/action or changing its route.
- Changing semantics of an existing field.
- Tightening validation so previously valid requests now fail.

**NOT a major bump:**
- Adding optional fields to Requests.
- Adding new fields to Responses (consumers MUST ignore unknown fields).
- Adding new endpoints/actions or new resources.
- Relaxing validation.

When in doubt, create a new version. The cost of an unnecessary v2 is small. The cost of breaking a consumer is large.

## Sunset and removal

A deprecated version stays available for at least one full release cycle before removal:

1. `api-deprecated-versions` header (automatic).
2. OpenAPI document marks deprecated operations (automatic).
3. A scheduled removal communicated to all consumer teams.

Removal means deleting the endpoint class or controller — the route disappears and requests return 404.

## OpenAPI integration

See [openapi](openapi.md). The combination of `AddApiVersioning()` + `Microsoft.AspNetCore.OpenApi` produces one document per version (`/openapi/v1.json`, `/openapi/v2.json`). Scalar UI lets users switch between them.

## What NOT to do

- Don't read versions from headers (`X-Version`, `Accept-Version`). URL segment only.
- Don't use query strings (`?version=1`). URL segment only.
- Don't mutate v1 contracts when making breaking changes. Create a v2 instead.
- Don't share a controller class with both `[ApiVersion(1.0)]` AND `[ApiVersion(2.0)]`. Each version is its own class.
- Don't skip versioning "because it's an internal API". Internal APIs become external the day a sister team consumes them.
