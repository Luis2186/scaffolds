using App.Template.Api.Http;

namespace App.Template.Api.Features.Orders.CancelOrder;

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
