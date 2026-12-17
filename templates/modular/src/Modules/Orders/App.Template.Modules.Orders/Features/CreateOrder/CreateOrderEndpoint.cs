using App.Template.SharedKernel.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace App.Template.Modules.Orders.Features.CreateOrder;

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
