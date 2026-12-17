using App.Template.SharedKernel.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace App.Template.Modules.Orders.Features.CancelOrder;

internal sealed class CancelOrderEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app
        .MapPost("orders/{id:guid}/cancel", async (Guid id, CancelOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(id, ct)).ToHttp(() => TypedResults.NoContent()))
        .WithName("CancelOrder")
        .WithTags("Orders")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);
}
