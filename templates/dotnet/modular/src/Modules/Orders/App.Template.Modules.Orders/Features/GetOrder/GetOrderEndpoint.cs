using App.Template.SharedKernel.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace App.Template.Modules.Orders.Features.GetOrder;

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
