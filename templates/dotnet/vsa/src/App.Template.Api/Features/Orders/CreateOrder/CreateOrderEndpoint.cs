using App.Template.Api.Http;

namespace App.Template.Api.Features.Orders.CreateOrder;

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
