# Anti-Patterns

Every entry below is a real mistake the codebase MUST refuse. They are listed here because they look reasonable until you understand the cost.

## Cross-style (applies to both Minimal APIs and Controllers)

### ❌ Business logic inside the endpoint / controller

```csharp
// Minimal API
private static async Task<IResult> Handle(
    [FromBody] CreateOrderRequest request,
    SalesDbContext db,  // WRONG — inject ISender, not DbContext
    CancellationToken ct)
{
    if (await db.Orders.AnyAsync(o => o.Reference == request.Reference, ct))
        return TypedResults.Conflict(new { error = "reference taken" });

    // ... more domain logic ...
}

// Controller
[HttpPost]
public async Task<IActionResult> Create(
    CreateOrderRequest request, SalesDbContext db, CancellationToken ct)
{
    if (await db.Orders.AnyAsync(o => o.Reference == request.Reference, ct))
        return Conflict(new { error = "reference taken" });
    // ...
}
```

Reasons:
- Domain rules belong in the entity factory or command handler.
- Untestable without a full HTTP stack.
- Mixes HTTP, application, and domain concerns in one place.

Correct: thin endpoint → `ISender.Send(command, ct)` → `result.Match(...)`.

### ❌ try/catch in endpoints or controllers

```csharp
try
{
    var result = await sender.Send(command, ct);
    return TypedResults.Ok(result.Value);
}
catch (Exception ex)
{
    return TypedResults.Problem(ex.Message);
}
```

Reasons:
- Bypasses `IExceptionHandler`, breaking the global ProblemDetails contract.
- Leaks exception messages to clients (security risk).
- Each endpoint handles errors differently (inconsistency).

Correct: no `try`/`catch`. Let `IExceptionHandler` translate.

### ❌ Ignoring the Result

```csharp
var result = await sender.Send(command, ct);
return TypedResults.Ok();   // Discards potential failure
```

Always: `return result.Match(onSuccess: ..., onFailure: e => e.ToProblem(...))`.

### ❌ Logging the entire request body

```csharp
logger.LogInformation("Request: {Body}", request);
```

Request bodies contain PII, tokens, and secrets. Log only explicitly chosen safe fields.

### ❌ Missing CancellationToken

```csharp
// Minimal
private static async Task<IResult> Handle([AsParameters] ListOrdersQueryParams p, ISender sender)
{
    var result = await sender.Send(p.ToQuery(), CancellationToken.None);
    ...
}

// Controller
public async Task<IActionResult> List([AsParameters] ListOrdersQueryParams p)
{
    var result = await sender.Send(p.ToQuery(), CancellationToken.None);
    ...
}
```

Always: `CancellationToken ct` as the LAST parameter, forwarded as `ct`. `CA2016` triggers a build error per `.editorconfig`.

### ❌ Injecting DbContext, repositories, or external clients directly

```csharp
// Minimal
private static async Task<IResult> Handle(SalesDbContext db, ...) { ... }

// Controller
public sealed class OrdersController(SalesDbContext db) : ControllerBase { ... }
```

Endpoints/controllers depend on `ISender` (and `IOptions<T>` when necessary). Anything else is a layering violation. Architecture tests catch this.

### ❌ Validation in the endpoint / controller

```csharp
// Minimal
if (string.IsNullOrEmpty(request.Reference))
    return TypedResults.Problem("Reference is required.", statusCode: 400);

// Controller
if (!ModelState.IsValid) return BadRequest(ModelState);
```

Validation lives in the Mediator `ValidationBehavior` pipeline (see `vsa-cqrs`). For controllers, `SuppressModelStateInvalidFilter = true` is mandatory — the pipeline handles validation, not the model state.

### ❌ Different error shapes per endpoint

```csharp
return TypedResults.Problem("not allowed");           // raw string detail only
return TypedResults.Json(new { msg = "x" }, statusCode: 400);  // ad-hoc object
return Results.BadRequest(ModelState);                // ModelStateDictionary
```

All error responses are Problem Details via `error.ToProblem(...)`. One shape, always.

### ❌ Mixing endpoint styles within a project

A project picks one style — Minimal APIs OR Controllers — and uses it everywhere. Mixing creates two different programming models, two different OpenAPI annotation paths, and double the onboarding cost.

### ❌ Using FastEndpoints or other endpoint libraries

FastEndpoints, Carter, Refit (server side), etc. introduce a third-party abstraction over the framework. Use raw Minimal APIs (`IApiEndpoint` pattern) or raw MVC Controllers. No wrappers.

---

## Minimal API–specific anti-patterns

### ❌ Fat Handle method

```csharp
private static async Task<IResult> Handle(
    [FromBody] CreateOrderRequest request,
    ISender sender,
    SomeOtherService svc,
    AnotherService another,
    CancellationToken ct)
{
    // 60 lines of logic here
}
```

The Handle method must be thin: parse → send → match. Logic goes into the Command/Query handler. If you need more than ~10 lines in Handle, something is wrong.

### ❌ Not using IApiEndpoint — bare `app.Map*` calls in Program.cs

```csharp
// Program.cs
app.MapPost("/api/orders", async ([FromBody] CreateOrderRequest req, ISender s, CancellationToken ct) =>
{
    // ...
});
```

This works for trivial demos, not for modular monoliths. Without `IApiEndpoint`, each module cannot own its endpoints, auto-registration is impossible, and `Program.cs` grows unboundedly.

### ❌ Using `Results.*` instead of `TypedResults.*`

```csharp
return Results.Ok(response);     // runtime-typed, worse OpenAPI inference
return Results.Problem(...);     // runtime-typed
```

Use `TypedResults.Ok(response)` and `TypedResults.Problem(...)`. Compile-time type safety and better OpenAPI document generation.

### ❌ Calling `[FromServices]` on ISender

```csharp
private static async Task<IResult> Handle(
    [FromBody] CreateOrderRequest request,
    [FromServices] ISender sender,   // WRONG — redundant, ASP.NET resolves services automatically
    CancellationToken ct)
```

ASP.NET Core automatically resolves registered services as handler parameters — no `[FromServices]` needed.

---

## Controller–specific anti-patterns

### ❌ Using `Results.Ok` / `Results.Problem` inside a controller

`Results` and `TypedResults` are Minimal API helpers that return `IResult`. Controllers return `IActionResult`. Mixing them compiles but produces inconsistent OpenAPI output and breaks middleware that inspects `IActionResult`.

Use `Ok`, `NoContent`, `BadRequest`, `CreatedAtAction`, etc. — all available from `ControllerBase`.

### ❌ Action methods returning `Task` (no result)

`Task` does not allow content-type negotiation or response documentation. Always `Task<IActionResult>` or `Task<ActionResult<T>>`.

### ❌ `[Route]` on the controller without `{version}` segment

`Asp.Versioning.Mvc` expects `/api/v{version:apiVersion}/[controller]`. Missing the version segment yields silent routing oddities.

### ❌ Calling `await` on the same async result twice

```csharp
var task = sender.Send(query, ct);
var r1 = await task;
var r2 = await task;  // same value silently — always a bug
```

Always one `await` per `Task`.

---

## Versioning anti-patterns

### ❌ Reading version from a header

`ApiVersionReader = new HeaderApiVersionReader("X-Version")` is technically possible but explicitly disabled. URL segment only.

### ❌ Mutating v1 to "fix" a breaking change

Add a v2 endpoint/controller. Leave v1 frozen. Mutating shipped contracts breaks live consumers.

### ❌ Skipping versioning "because it's internal"

Internal APIs become external when a second team consumes them. Version from day 1.

---

## OpenAPI anti-patterns

### ❌ Maintaining a hand-written `openapi.json`

The OpenAPI document is generated from code. A hand-written file drifts immediately.

### ❌ Putting secrets in examples

Generated documentation may be published to consumers, indexed by tools, cached by browsers. Never put real tokens, IDs, or PII in examples.

### ❌ Exposing Scalar UI in production without auth

Scalar exposes every endpoint, including admin ones. Keep it disabled in production or gate it behind `RequireAuthorization(...)`.

---

## Mapping and DTO anti-patterns

### ❌ AutoMapper, Mapster, or any reflection-based mapper

Mapping is a contract. Hiding it in convention magic breaks during refactors, and compile-time mistakes become runtime exceptions. The `vsa-architecture` Hard Rules ban them.

Use manual extensions: `request.ToCommand()`, `entity.ToResponse()`.

### ❌ Sharing the same DTO for Request and Response

The client believes it can SET `Id` and `CreatedAt` on create. It can't. Always two DTOs: `CreateXRequest` (input) and `XResponse` (output).

### ❌ Returning the entity directly

```csharp
return TypedResults.Ok(await db.Orders.FindAsync(id));  // leaks EF entity
```

Always map to a Response DTO. The OpenAPI doc shows the wrong shape otherwise, and renaming a domain property breaks the API contract silently.

---

## Error handling anti-patterns

### ❌ Catching `Exception` to log then re-throw

```csharp
try { /* ... */ }
catch (Exception ex) { logger.LogError(ex, "..."); throw; }
```

`IExceptionHandler` logs centrally. Local logging duplicates events and pollutes traces.

### ❌ Returning 500 manually

```csharp
return TypedResults.Problem("something went wrong", statusCode: 500);
// or in controllers:
return StatusCode(500, "something went wrong");
```

Let exceptions propagate to `IExceptionHandler`. Manual 500s carry no `traceId` and no `instance`.
