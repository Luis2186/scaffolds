namespace App.Template.SharedKernel.Messaging;

/// <summary>
/// Reacts to an event of another module. Delivery is at least once and without a guaranteed order,
/// so handling the same event twice must have the same effect as handling it once.
/// </summary>
public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken ct);
}
