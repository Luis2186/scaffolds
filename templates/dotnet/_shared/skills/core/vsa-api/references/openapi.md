# OpenAPI and Scalar Setup

Use the built-in `Microsoft.AspNetCore.OpenApi` package to produce OpenAPI documents and `Scalar.AspNetCore` to serve a UI. Swashbuckle is NOT used. Configuration is the same for both Minimal APIs and Controllers; only annotation syntax differs.

## Why built-in + Scalar instead of Swashbuckle

- `Microsoft.AspNetCore.OpenApi` is Microsoft's actively-developed first-party package — Swashbuckle is in maintenance mode and has not kept pace since .NET 9.
- Scalar is a modern UI: faster, cleaner, supports versioning, OAuth flows, and dark mode.
- One fewer dependency to track for CVEs.

## Packages

```xml
<PackageReference Include="Microsoft.AspNetCore.OpenApi" />
<PackageReference Include="Scalar.AspNetCore" />
```

`Microsoft.AspNetCore.OpenApi` ships with the .NET SDK — its version is implicitly aligned with the TargetFramework.

## Host wireup (shared for both styles)

```csharp
// {RootNamespace}.Host/Program.cs

builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Info.Title       = "{RootNamespace}";
        document.Info.Version     = "v1";
        document.Info.Description = "Short description of what this API exposes.";
        document.Info.Contact     = new() { Name = "API team", Email = "api-team@example.com" };
        return Task.CompletedTask;
    });

    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

// Add one entry per version
builder.Services.AddOpenApi("v2", options =>
{
    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Info.Title   = "{RootNamespace}";
        document.Info.Version = "v2";
        return Task.CompletedTask;
    });
});

// After app.Build():
app.MapOpenApi("/openapi/{documentName}.json");

if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    app.MapScalarApiReference(options =>
    {
        options.Title = "{RootNamespace}";
        options.Theme = ScalarTheme.BluePlanet;
        options.AddDocument("v1");
        options.AddDocument("v2");
    });
}
```

In production, the OpenAPI JSON endpoints remain accessible (consumers need them) but Scalar UI is OFF by default. Enable it explicitly per environment if needed, behind `RequireAuthorization()`.

## Endpoint annotations — Minimal APIs

Use fluent methods on the route builder. No attributes on handler methods:

```csharp
public void MapEndpoint(IEndpointRouteBuilder app)
{
    app.MapPost("/orders", Handle)
        .WithName("CreateOrder")                        // operation ID + Location header helper
        .WithTags("Orders")                             // groups in Scalar UI
        .WithSummary("Creates a new order.")            // short summary
        .WithDescription("Validates, then creates a new order for the given customer.")
        .Produces<CreatedResource>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);
}
```

- `.WithName(...)` is required when using `TypedResults.Created(...)` — the framework uses the operation name to build the `Location` header.
- Prefer a typed return (`TypedResults`, `Results<Ok<T>, ProblemHttpResult>`): the document takes the success from the code. Where the project bans `.Produces` (`BannedSymbols.txt`), that is the only way.
- `.Produces<T>(statusCode)` (generic) — only for an endpoint that returns `IResult`; nothing checks that it is true. NEVER `.Produces(statusCode, typeof(T))`.
- `.ProducesProblem(statusCode)` — annotates a Problem Details error response.
- `.WithTags(...)` groups endpoints in Scalar and in the OpenAPI document.

## Endpoint annotations — Controllers

Use attributes on the controller and action. XML doc comments feed into the OpenAPI description:

```csharp
/// <summary>
/// Creates a new order for a customer.
/// </summary>
/// <param name="request">Order data.</param>
/// <param name="ct">Cancellation token.</param>
/// <response code="201">Order created. The new ID is in the body and Location header.</response>
/// <response code="400">Validation failed. See the Problem Details body.</response>
/// <response code="409">An order with that reference already exists for this customer.</response>
[HttpPost]
[ProducesResponseType<CreatedResource>(StatusCodes.Status201Created)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
public async Task<IActionResult> Create(
    [FromBody] CreateOrderRequest request,
    CancellationToken ct) { /* ... */ }
```

- `[ProducesResponseType<T>(StatusCodes.X)]` (generic) — compile-time safe. NEVER the `typeof(T)` overload.
- XML doc comments are required on every public action. Reviewers reject controllers without them.
- `<GenerateDocumentationFile>true</GenerateDocumentationFile>` must be set in `Directory.Build.props` (done by `vsa-architecture` skill).

## Authentication in OpenAPI (both styles)

```csharp
// BearerSecuritySchemeTransformer.cs
internal sealed class BearerSecuritySchemeTransformer(
    IAuthenticationSchemeProvider authenticationSchemeProvider)
    : IOpenApiDocumentTransformer
{
    public async Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        var authenticationSchemes = await authenticationSchemeProvider
            .GetAllSchemesAsync();

        if (authenticationSchemes.Any(s => s.Name == JwtBearerDefaults.AuthenticationScheme))
        {
            document.Components ??= new();
            document.Components.SecuritySchemes ??= new Dictionary<string, OpenApiSecurityScheme>();
            document.Components.SecuritySchemes["bearerAuth"] = new OpenApiSecurityScheme
            {
                Type   = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            };
        }
    }
}
```

Registered via `options.AddDocumentTransformer<BearerSecuritySchemeTransformer>()` on each version.

## Examples

Provide examples on Request DTOs for better consumer DX:

```csharp
// Works for both styles — the DTO is shared
public sealed record CreateOrderRequest(
    Guid CustomerId,
    string Reference,
    string? Notes)
{
    public static CreateOrderRequest Example => new(
        CustomerId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
        Reference: "ORD-2026-000123",
        Notes: "Deliver before Friday.");
}
```

A document transformer can attach `Example` to the matching schema, or write the example into the XML doc comment on the parameter (Controllers).

## What NOT to do

- Don't add Swashbuckle. Its presence in any csproj is a build-time error in `Directory.Packages.props`.
- Don't expose Scalar UI in production without an authorization gate.
- Don't put secrets, internal IDs, or PII in OpenAPI examples.
- Don't manually maintain a parallel `openapi.json` file. The spec is generated from code — the code is the contract.
- **Minimal APIs**: Don't use `Results.*` instead of `TypedResults.*` — the typed variants produce better OpenAPI output.
- **Controllers**: Don't use `[ProducesResponseType(typeof(T), StatusCodes.X)]` — use the generic `[ProducesResponseType<T>(StatusCodes.X)]` overload.
