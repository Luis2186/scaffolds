using App.Template.SharedKernel.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace App.Template.Modules.Notifications.Features.ListNotifications;

internal sealed class ListNotificationsEndpoint : IApiEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app
        .MapGet("notifications", async (Guid orderId, ListNotificationsHandler handler, CancellationToken ct) =>
            TypedResults.Ok(await handler.HandleAsync(orderId, ct)))
        .WithName("ListNotifications")
        .WithTags("Notifications");
}
