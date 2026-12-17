namespace App.Template.SharedKernel.Messaging;

/// <summary>A fact that other modules can react to. It lives in the module's Contracts project,
/// with an <see cref="IntegrationEventNameAttribute"/>.</summary>
public interface IIntegrationEvent
{
    /// <summary>Identifies the event, so a handler can recognize a repeated delivery.</summary>
    Guid EventId { get; }

    DateTimeOffset OccurredOn { get; }
}
