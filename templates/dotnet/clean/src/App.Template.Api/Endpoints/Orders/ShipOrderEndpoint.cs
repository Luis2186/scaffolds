using App.Template.Api.Http;
using App.Template.Application.Orders.ShipOrder;

namespace App.Template.Api.Endpoints.Orders;

internal sealed class ShipOrderEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app
        .MapPost("orders/{id:guid}/ship", async (Guid id, ShipOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(id, ct)).ToHttp(() => TypedResults.NoContent()))
        .WithName("ShipOrder")
        .WithTags("Orders")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);
}
