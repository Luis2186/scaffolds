namespace App.Template.Modules.Notifications.Domain;

/// <summary>A message for a customer. Sending it by email would be the next feature.</summary>
internal sealed class Notification(Guid id, Guid eventId, Guid orderId, string message, DateTimeOffset createdAt)
{
    public Guid Id { get; private set; } = id;

    /// <summary>The event that caused it. Unique, so a repeated delivery cannot create a second one.</summary>
    public Guid EventId { get; private set; } = eventId;

    public Guid OrderId { get; private set; } = orderId;

    public string Message { get; private set; } = message;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;
}
