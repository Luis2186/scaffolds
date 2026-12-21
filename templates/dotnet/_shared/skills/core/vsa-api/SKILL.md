---
name: vsa-api
description: "Trigger: API endpoint, minimal API, IApiEndpoint, controller, Problem Details, API versioning, OpenAPI, Scalar, health checks. Minimal API OR Controller endpoints + shared cross-cutting conventions for ASP.NET Core."
license: MIT
metadata:
  author: scaffolds
  version: "2.0"
---

## Activation Contract

- Creating a new HTTP endpoint (Minimal API) or action (Controller) in a module's `Presentation` project.
- Configuring global error handling, Problem Details, OpenAPI/Scalar, CORS, security headers, rate limiting, health checks, or custom middleware.
- Setting up API versioning or rate-limit policies.
- Mapping `Result<T>` from handlers into HTTP responses.

## Endpoint Style

Two supported styles — pick ONE per project and never mix them:

| Style | When to choose |
|---|---|
| **Minimal APIs via `IApiEndpoint`** (default/recommended) | Less ceremony, one endpoint class per slice, co-located with the feature, fits VSA naturally, library-free. |
| **MVC Controllers (`[ApiController]`)** | Team prefers MVC patterns, heavy filter pipelines, `[ModelBinder]` customization, or you are extending an existing controller codebase. |

The choice is made once at project inception. All cross-cutting conventions (Problem Details, versioning, OpenAPI, auth, rate limiting, health checks, middleware) are identical for both styles.

## Hard Rules

- **Two supported endpoint styles — Minimal APIs via `IApiEndpoint` + auto-registration (default/recommended) and MVC Controllers (`[ApiController]`) as a first-class alternative. Pick ONE style per project; NEVER mix them. NEVER FastEndpoints or other endpoint libraries.**
- The endpoint/controller is thin: parse HTTP request → `ISender.Send(command/query, ct)` → map `Result` to HTTP response. NO business logic, NO data access.
- Inject dependencies via primary constructor. Use Mediator's `ISender` (not module-specific handler interfaces).
- All error responses are Problem Details (RFC 9457). NEVER raw exceptions, NEVER ad-hoc error shapes.
- Global exception handling goes through `IExceptionHandler` + `AddProblemDetails`. NEVER `try`/`catch` in endpoints or controllers.
- Request DTOs are separate from Command/Query. Response DTOs are separate from entities. Map manually via `internal static class XRequestMapping`.
- Every endpoint/action MUST accept `CancellationToken` as its last parameter and forward it to `ISender.Send(...)`.
- API versioning is mandatory from day 1. Default version is `1.0`. Use `Asp.Versioning.Http` (Minimal) or `Asp.Versioning.Mvc` (Controllers). NEVER the deprecated `Microsoft.AspNetCore.Mvc.Versioning`.
- OpenAPI uses built-in `Microsoft.AspNetCore.OpenApi`. UI uses `Scalar.AspNetCore`. NEVER Swashbuckle.
- Validation lives in the Mediator `ValidationBehavior` pipeline (see `vsa-cqrs`), NOT in endpoints or controllers. For Controllers, disable `[ApiController]` auto-400 with `ApiBehaviorOptions.SuppressModelStateInvalidFilter = true`.
- Use generic `Produces<T>(StatusCodes.X)` (Minimal) or `[ProducesResponseType<T>(StatusCodes.X)]` (Controllers). NEVER the `typeof(T)` overload.
- Authorization uses named policies — `.RequireAuthorization("PolicyName")` (Minimal) or `[Authorize(Policy = "...")]` (Controllers). NEVER ad-hoc role checks inside endpoints.
- Native AOT: Minimal APIs support it; Controllers do NOT (reflection-based). Only annotate AOT if the project targets it and Minimal APIs are chosen.

## Decision Gates

| Need | Action |
|---|---|
| **Choosing endpoint style** | Minimal API (default, co-located per slice) vs Controllers (alternative). See "Endpoint Style" above and the two style references. |
| New resource / feature | Minimal: new `IApiEndpoint` class in `Features/{Feature}/`. Controllers: new `{Resource}Controller.cs` in `Presentation/{Resource}/`. |
| New action | Minimal: new route registration in `MapEndpoint`. Controllers: new `[HttpVerb]` method. |
| Error mapping | `result.Match(TypedResults..., e => e.ToProblem())` (Minimal) or `result.Match(onSuccess: ..., onFailure: e => e.ToProblem(HttpContext))` (Controllers). NEVER `throw`, NEVER `return BadRequest(...)` directly. |
| Pagination | `PagedQueryParams` bound from query string + `PagedResponse<T>` from SharedKernel. Style-neutral. |
| Auth required | `.RequireAuthorization("PolicyName")` (Minimal) or `[Authorize(Policy = "...")]` (Controllers). Policies registered in Host. |
| Rate limit | `.RequireRateLimiting("policyName")` (Minimal) or `[EnableRateLimiting("policyName")]` (Controllers). Policy registered in Host's `Program.cs`. |
| New API version | Versioned route group (Minimal) or `[ApiVersion(2.0)]` on new controller (Controllers). See [versioning](references/versioning.md). |
| Long-running idempotent op | Accept `Idempotency-Key` header. See [host-config](references/host-config.md). |
| OpenAPI documentation | `.WithName/.WithTags/.Produces<T>` (Minimal) or `[ProducesResponseType<T>(StatusCodes.X)]` + XML doc comments (Controllers). See [openapi](references/openapi.md). |
| Output cache (rare) | `.CacheOutput(...)` (Minimal) or `[OutputCache(Duration = N, Tags = [...])]` (Controllers). Opt-in only for stable reads. |
| Health checks | `AddHealthChecks()` + checks per dependency. See [health-checks](references/health-checks.md). |
| Custom middleware | `IMiddleware` (factory-based, DI-friendly). See [middleware](references/middleware.md). |

## Execution Steps

1. Confirm the endpoint style for this project (Minimal APIs or Controllers). If not established, default to Minimal APIs.
2. **Minimal APIs**: Create `{Feature}.Endpoint.cs` in `Features/{Feature}/` implementing `IApiEndpoint`. Define the Request DTO and mapping in the same folder. Register endpoints via `RegisterApiEndpointsFromAssemblyContaining<T>()` + `MapApiEndpoints()`. See [endpoint-patterns-minimal](references/endpoint-patterns-minimal.md).
3. **Controllers**: Create `{Resource}Controller.cs` in `Presentation/{Resource}/`. Define the Request DTO and `{Verb}{Resource}RequestMapping` static class. See [endpoint-patterns-controllers](references/endpoint-patterns-controllers.md).
4. Both styles: `await sender.Send(command/query, ct)` → `result.Match(onSuccess, onFailure: e => e.ToProblem(...))`. See [result-mapping](references/result-mapping.md).
5. For new cross-cutting concerns (versioning policy, CORS origin, rate-limit policy, health check), update `Program.cs` per [host-config](references/host-config.md). Otherwise, leave Host untouched.

## Output Contract

- **Minimal**: `{Feature}.Endpoint.cs` with `IApiEndpoint` implementation + Request DTO + mapping extension.
- **Controllers**: `{Resource}Controller.cs` with all actions, attribute routing, and OpenAPI annotations + Request DTO + `*RequestMapping` static class.
- `Program.cs` updated ONLY if a new global concern was introduced.
- Architecture tests updated if a new presentation pattern was introduced.

## References

- [Endpoint patterns — Minimal APIs](references/endpoint-patterns-minimal.md)
- [Endpoint patterns — Controllers](references/endpoint-patterns-controllers.md)
- [Result to HTTP mapping](references/result-mapping.md)
- [Versioning and deprecation](references/versioning.md)
- [OpenAPI and Scalar setup](references/openapi.md)
- [Cross-cutting Host configuration](references/host-config.md)
- [Health checks](references/health-checks.md)
- [Custom middleware](references/middleware.md)
- [Anti-patterns](references/anti-patterns.md)
