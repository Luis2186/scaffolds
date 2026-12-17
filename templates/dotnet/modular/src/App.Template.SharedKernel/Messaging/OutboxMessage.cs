using System.Text.Json;

namespace App.Template.SharedKernel.Messaging;

/// <summary>An integration event waiting to be delivered, saved in the same transaction as the change.</summary>
public sealed class OutboxMessage
{
    public const int MaxAttempts = 10;

    public OutboxMessage(Guid id, string type, string content, DateTimeOffset occurredOn)
    {
        Id = id;
        Type = type;
        Content = content;
        OccurredOn = occurredOn;
        NextAttemptOn = occurredOn;
    }

    public Guid Id { get; private set; }

    public string Type { get; private set; }

    public string Content { get; private set; }

    public DateTimeOffset OccurredOn { get; private set; }

    public DateTimeOffset NextAttemptOn { get; private set; }

    public DateTimeOffset? ProcessedOn { get; private set; }

    public int Attempts { get; private set; }

    public string? Error { get; private set; }

    public static OutboxMessage From(IIntegrationEvent integrationEvent)
    {
        Type type = integrationEvent.GetType();
        return new OutboxMessage(
            integrationEvent.EventId,
            IntegrationEventName.Of(type),
            JsonSerializer.Serialize(integrationEvent, type),
            integrationEvent.OccurredOn);
    }

    public void MarkProcessed(DateTimeOffset now)
    {
        ProcessedOn = now;
        Error = null;
    }

    /// <summary>Waits 2, 4, 8... seconds between attempts and gives up after <see cref="MaxAttempts"/>.</summary>
    public void MarkFailed(string error, DateTimeOffset now)
    {
        Attempts++;
        Error = error;
        NextAttemptOn = now.AddSeconds(Math.Pow(2, Attempts));
    }
}
