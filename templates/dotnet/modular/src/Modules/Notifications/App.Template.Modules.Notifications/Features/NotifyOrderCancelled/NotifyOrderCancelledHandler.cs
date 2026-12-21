using App.Template.Modules.Notifications.Domain;
using App.Template.Modules.Notifications.Persistence;
using App.Template.Modules.Orders.Contracts;
using App.Template.SharedKernel.Messaging;
using Microsoft.EntityFrameworkCore;

namespace App.Template.Modules.Notifications.Features.NotifyOrderCancelled;

internal sealed class NotifyOrderCancelledHandler(NotificationsDbContext db, TimeProvider clock)
    : IIntegrationEventHandler<OrderCancelledIntegrationEvent>
{
    public async Task HandleAsync(OrderCancelledIntegrationEvent integrationEvent, CancellationToken ct)
    {
        if (await db.Notifications.AnyAsync(n => n.EventId == integrationEvent.EventId, ct))
        {
            return;
        }

        DateTimeOffset now = clock.GetUtcNow();
        Guid id = Guid.CreateVersion7(now);
        db.Notifications.Add(new Notification(
            id,
            integrationEvent.EventId,
            integrationEvent.OrderId,
            $"{integrationEvent.CustomerName}, your order was cancelled.",
            now));
        await db.SaveChangesAsync(ct);
    }
}
