using App.Template.Modules.Notifications.Persistence;
using Microsoft.EntityFrameworkCore;

namespace App.Template.Modules.Notifications.Features.ListNotifications;

internal sealed class ListNotificationsHandler(NotificationsDbContext db)
{
    private const int MaxResults = 50;

    public Task<List<NotificationResponse>> HandleAsync(Guid orderId, CancellationToken ct) =>
        db.Notifications
            .Where(n => n.OrderId == orderId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(MaxResults)
            .Select(n => new NotificationResponse(n.Id, n.OrderId, n.Message, n.CreatedAt))
            .ToListAsync(ct);
}
