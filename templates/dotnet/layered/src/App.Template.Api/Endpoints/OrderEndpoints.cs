using App.Template.Api.Http;
using App.Template.Business.Orders;

namespace App.Template.Api.Endpoints;

/// <summary>Translates HTTP to <see cref="OrderService"/> calls. No rules here.</summary>
internal sealed class OrderEndpoints : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        RouteGroupBuilder orders = app.MapGroup("orders").WithTags("Orders");

        orders.MapPost("", async (CreateOrderRequest request, OrderService service, CancellationToken ct) =>
            {
                Guid id = await service.CreateAsync(request, ct);
                return TypedResults.CreatedAtRoute(new { id }, "GetOrder", new { id, version = "1" });
            })
            .WithName("CreateOrder")
            .WithValidation<CreateOrderRequest>();

        orders.MapGet("{id:guid}", async (Guid id, OrderService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp(order => TypedResults.Ok(order)))
            .WithName("GetOrder")
            .Produces<OrderResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        orders.MapPost("{id:guid}/ship", async (Guid id, OrderService service, CancellationToken ct) =>
                (await service.ShipAsync(id, ct)).ToHttp(() => TypedResults.NoContent()))
            .WithName("ShipOrder")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        orders.MapPost("{id:guid}/cancel", async (Guid id, OrderService service, CancellationToken ct) =>
                (await service.CancelAsync(id, ct)).ToHttp(() => TypedResults.NoContent()))
            .WithName("CancelOrder")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
