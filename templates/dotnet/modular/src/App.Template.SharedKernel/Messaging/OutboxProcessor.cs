using System.Text.Json;
using App.Template.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace App.Template.SharedKernel.Messaging;

/// <summary>Delivers the pending events of one module to their handlers.</summary>
internal sealed partial class OutboxProcessor<TContext>(
    IServiceScopeFactory scopes,
    IEnumerable<IntegrationEventSubscription> subscriptions,
    TimeProvider clock,
    ILogger<OutboxProcessor<TContext>> logger) : BackgroundService
    where TContext : OutboxDbContext
{
    private const int BatchSize = 20;
    private static TimeSpan PollInterval => TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(PollInterval, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                while (await ProcessBatchAsync(stoppingToken) == BatchSize)
                {
                    // A full batch means there may be more waiting.
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // The database may be down for a moment; the next tick tries again.
                LogBatchFailed(exception);
            }
        }
    }

    private async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        TContext db = scope.ServiceProvider.GetRequiredService<TContext>();
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(ct);

        // SKIP LOCKED lets several instances of the API share the work without repeating it.
        // The schema is a constant of the module, never user input.
        string sql = $$"""
            SELECT * FROM {{db.Schema}}.outbox_messages
            WHERE processed_on IS NULL AND attempts < {0} AND next_attempt_on <= {1}
            ORDER BY occurred_on
            LIMIT {2}
            FOR UPDATE SKIP LOCKED
            """;
        DateTimeOffset now = clock.GetUtcNow();
#pragma warning disable S2077 // The schema is a constant of the module, never user input
        List<OutboxMessage> messages = await db.OutboxMessages
            .FromSqlRaw(sql, OutboxMessage.MaxAttempts, now, BatchSize)
            .ToListAsync(ct);
#pragma warning restore S2077

        foreach (OutboxMessage message in messages)
        {
            await DeliverAsync(message, ct);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return messages.Count;
    }

    private async Task DeliverAsync(OutboxMessage message, CancellationToken ct)
    {
        try
        {
            IntegrationEventSubscription[] handlers =
                [.. subscriptions.Where(s => s.EventName == message.Type)];

            if (handlers.Length == 0)
            {
                // Marking it as processed would lose it without anyone knowing.
                throw new InvalidOperationException($"No handler is registered for {message.Type}.");
            }

            foreach (IntegrationEventSubscription subscription in handlers)
            {
                object integrationEvent = JsonSerializer.Deserialize(message.Content, subscription.EventType)
                    ?? throw new JsonException("The event content is null.");

                // Each handler gets its own scope, so one failure does not leak into the next.
                await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                await subscription.HandleAsync(scope.ServiceProvider, integrationEvent, ct);
            }

            DateTimeOffset processedOn = clock.GetUtcNow();
            message.MarkProcessed(processedOn);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            DateTimeOffset failedOn = clock.GetUtcNow();
            message.MarkFailed(exception.Message, failedOn);
            if (message.Attempts < OutboxMessage.MaxAttempts)
            {
                LogDeliveryFailed(exception, message.Id, message.Type, message.Attempts, OutboxMessage.MaxAttempts);
            }
            else
            {
                LogGaveUp(exception, message.Id, message.Type, message.Attempts);
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "Reading the outbox failed; retrying on the next tick")]
    private partial void LogBatchFailed(Exception exception);

    [LoggerMessage(LogLevel.Error, "Delivering {EventId} ({EventType}) failed, attempt {Attempt} of {MaxAttempts}")]
    private partial void LogDeliveryFailed(
        Exception exception, Guid eventId, string eventType, int attempt, int maxAttempts);

    [LoggerMessage(LogLevel.Critical, "Gave up on {EventId} ({EventType}) after {Attempts} attempts; it needs a person")]
    private partial void LogGaveUp(Exception exception, Guid eventId, string eventType, int attempts);
}
