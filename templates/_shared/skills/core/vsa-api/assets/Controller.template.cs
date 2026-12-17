// Template: REST controller for a single aggregate resource.
// Drop into: src/Modules/{Module}/{RootNamespace}.Modules.{Module}.Presentation/{Resource}/{Resource}Controller.cs
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//   {Module}        → PascalCase module name, e.g. Sales
//   {Resource}      → PascalCase resource name (plural), e.g. Orders
//   {Aggregate}     → PascalCase aggregate name (singular), e.g. Order

using System.Diagnostics;
using Asp.Versioning;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using {RootNamespace}.Modules.{Module}.Application.{Resource}.Create{Aggregate};
using {RootNamespace}.Modules.{Module}.Application.{Resource}.Get{Aggregate};
using {RootNamespace}.Modules.{Module}.Application.{Resource}.List{Resource};
using {RootNamespace}.Modules.{Module}.Application.{Resource}.Update{Aggregate};
using {RootNamespace}.SharedKernel;
using {RootNamespace}.SharedKernel.Authorization;
using {RootNamespace}.SharedKernel.Pagination;

namespace {RootNamespace}.Modules.{Module}.Presentation.{Resource};

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[Produces("application/json")]
public sealed class {Resource}Controller(ISender sender) : ControllerBase
{
    /// <summary>
    /// Creates a new {Aggregate}.
    /// </summary>
    /// <response code="201">The {Aggregate} was created.</response>
    /// <response code="400">Validation failed.</response>
    /// <response code="409">A conflicting {Aggregate} already exists.</response>
    [HttpPost]
    [ProducesResponseType<CreatedResource>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] Create{Aggregate}Request request,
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

    /// <summary>
    /// Retrieves a {Aggregate} by its identifier.
    /// </summary>
    /// <response code="200">The {Aggregate} was found.</response>
    /// <response code="404">No {Aggregate} matched the identifier.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<{Aggregate}Response>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<{Aggregate}Response>> GetById(
        [FromRoute] Guid id,
        CancellationToken ct)
    {
        var query = new Get{Aggregate}Query(id);

        Result<{Aggregate}Response> result = await sender.Send(query, ct);

        return result.Match<{Aggregate}Response, ActionResult<{Aggregate}Response>>(
            onSuccess: Ok,
            onFailure: error => error.ToProblem(HttpContext));
    }

    /// <summary>
    /// Updates an existing {Aggregate}.
    /// </summary>
    /// <response code="204">The {Aggregate} was updated.</response>
    /// <response code="400">Validation failed.</response>
    /// <response code="404">No {Aggregate} matched the identifier.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        [FromRoute] Guid id,
        [FromBody] Update{Aggregate}Request request,
        CancellationToken ct)
    {
        var command = request.ToCommand(id);

        Result result = await sender.Send(command, ct);

        return result.Match(
            onSuccess: () => NoContent(),
            onFailure: error => error.ToProblem(HttpContext));
    }

    /// <summary>
    /// Lists {Resource} with optional filters and pagination.
    /// </summary>
    /// <response code="200">A page of {Resource}.</response>
    [HttpGet]
    [ProducesResponseType<PagedResponse<{Aggregate}Response>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<{Aggregate}Response>>> List(
        [AsParameters] List{Resource}QueryParams parameters,
        CancellationToken ct)
    {
        var query = parameters.ToQuery();

        Result<PagedResponse<{Aggregate}Response>> result = await sender.Send(query, ct);

        return result.Match<PagedResponse<{Aggregate}Response>, ActionResult<PagedResponse<{Aggregate}Response>>>(
            onSuccess: Ok,
            onFailure: error => error.ToProblem(HttpContext));
    }
}
