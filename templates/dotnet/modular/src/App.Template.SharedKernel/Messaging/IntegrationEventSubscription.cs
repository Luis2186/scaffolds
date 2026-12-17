namespace App.Template.SharedKernel.Messaging;

/// <summary>Connects an event type with one handler.</summary>
public sealed record IntegrationEventSubscription(
    string EventName,
    Type EventType,
    Func<IServiceProvider, object, CancellationToken, Task> HandleAsync);
