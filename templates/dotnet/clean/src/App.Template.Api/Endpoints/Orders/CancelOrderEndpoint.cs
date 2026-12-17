using App.Template.Api.Http;
using App.Template.Application.Orders.CancelOrder;

namespace App.Template.Api.Endpoints.Orders;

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
