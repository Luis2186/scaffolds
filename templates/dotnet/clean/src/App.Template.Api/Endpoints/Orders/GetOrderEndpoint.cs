using App.Template.Api.Http;
using App.Template.Application.Orders.GetOrder;

namespace App.Template.Api.Endpoints.Orders;

internal sealed class GetOrderEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app
        .MapGet("orders/{id:guid}", async (Guid id, GetOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(id, ct)).ToHttp(order => TypedResults.Ok(order)))
        .WithName("GetOrder")
        .WithTags("Orders")
        .Produces<OrderResponse>()
        .ProducesProblem(StatusCodes.Status404NotFound);
}
