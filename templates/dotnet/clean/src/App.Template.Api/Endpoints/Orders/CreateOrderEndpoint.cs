using App.Template.Api.Http;
using App.Template.Application.Orders.CreateOrder;

namespace App.Template.Api.Endpoints.Orders;

internal sealed class CreateOrderEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app
        .MapPost("orders", async (CreateOrderCommand command, CreateOrderHandler handler, CancellationToken ct) =>
        {
            Guid id = await handler.HandleAsync(command, ct);
            return TypedResults.CreatedAtRoute(new { id }, "GetOrder", new { id, version = "1" });
        })
        .WithName("CreateOrder")
        .WithTags("Orders")
        .WithValidation<CreateOrderCommand>();
}
