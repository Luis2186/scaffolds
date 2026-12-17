namespace App.Template.Modules.Notifications.Features.ListNotifications;

internal sealed record NotificationResponse(Guid Id, Guid OrderId, string Message, DateTimeOffset CreatedAt);
