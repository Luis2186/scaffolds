---
name: dotnet-messaging
description: "Trigger: domain event, integration event, outbox, inbox, idempotency, message broker, background job — transport-agnostic messaging patterns; pluggable broker."
license: MIT
metadata:
  author: gentleman-programming
  version: "2.0"
---

## When to Use

- Publishing domain events within a module (in-process)
- Sending integration events across modules via Outbox
- Implementing the Outbox pattern for reliable, at-least-once delivery
- Adding a real message broker (RabbitMQ, Azure Service Bus, etc.) — pluggable
- Creating scheduled/recurring background jobs
- Implementing idempotent message consumers (Inbox pattern)

---

## Critical Rules

```
✅ Domain events = intra-module (same bounded context, in-process)
✅ Integration events = cross-module (different bounded contexts, via Outbox)
✅ Outbox pattern for reliable domain event → integration event publishing
✅ Integration events written to Outbox in the SAME transaction — NEVER published directly
✅ Domain events dispatched BEFORE the save (SavingChangesAsync), with the SAME DbContext — after the
   commit, a crash loses them, and another DbContext never saves the outbox row
✅ Domain event handlers only change that DbContext or add to the Outbox; they never call SaveChanges.
   Emails, HTTP calls and other external effects go in an integration event handler
✅ Inbox: claim the event FIRST, in the SAME transaction as the consumer's changes, per event AND consumer
✅ A failed delivery is retried with a growing wait; giving up is a Critical log, never a silent "processed"
✅ Integration events have a stable name; the outbox never stores the class name
✅ ONLY the Outbox processor publishes to the transport (via IIntegrationEventPublisher)
✅ Default transport = in-process dispatcher (modular monolith — no broker required)
✅ Real broker is PLUGGABLE — swap IIntegrationEventPublisher implementation
❌ NEVER: Publish integration events from handlers/app code directly (dual-write problem)
❌ NEVER: Check the inbox, run the handler and save the inbox row as separate steps (duplicates on a crash)
❌ NEVER: Domain events crossing module boundaries directly
❌ NEVER: Business logic in event handlers — keep handlers thin
❌ NEVER: Use IBus.Publish (MassTransit) — it bypasses the transactional outbox
   → Use IPublishEndpoint if adopting MassTransit's native transactional outbox
```

---

## Domain Events vs Integration Events

```
DOMAIN EVENT                          INTEGRATION EVENT
──────────────                        ─────────────────
Within ONE module                     Across modules
Published in-process                  Published via Outbox → transport
After SaveChanges returns (post-commit, via interceptor — NOT inside the DB transaction)    Via Outbox (eventual consistency)
Internal implementation detail        Public API contract
Can be refactored freely              Versioned, backward compatible
Uses IDomainEvent                     Uses IIntegrationEvent

Example:                              Example:
CompanyCreatedDomainEvent             CompanyCreatedIntegrationEvent
→ Log the creation                    → Personnel module creates default config
→ Update internal cache               → Documents module prepares templates
```

---

## Transport Abstraction

The core depends on ONE agnostic interface. The Outbox processor calls it; the
actual implementation decides whether to dispatch in-process or publish to a broker.

```csharp
// App.Common — core abstraction
public interface IIntegrationEventPublisher
{
    Task PublishAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken);
}
```

This is the ONLY dependency the Outbox processor takes. No MassTransit types leak
into core infrastructure.

---

## Integration Events

```csharp
// App.Common — public contract
public interface IIntegrationEvent
{
    Guid Id { get; }
    DateTimeOffset OccurredOnUtc { get; }
}

[AttributeUsage(AttributeTargets.Class)]
public sealed class IntegrationEventNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

// Public integration event (visible to other modules).
// The name is what the outbox stores: never change it, even if the class is renamed or moved.
[IntegrationEventName("companies.company-created")]
public sealed record CompanyCreatedIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredOnUtc,
    Guid CompanyId) : IIntegrationEvent;
```

```csharp
// Maps the stored name to its class. Create it at startup: a missing or repeated name must stop the app.
public sealed class IntegrationEventRegistry(params Assembly[] contracts)
{
    private readonly Dictionary<string, Type> _types = contracts
        .SelectMany(assembly => assembly.GetTypes())
        .Where(type => !type.IsInterface && !type.IsAbstract && type.IsAssignableTo(typeof(IIntegrationEvent)))
        .ToDictionary(NameOf);

    public static string NameOf(Type type)
        => type.GetCustomAttribute<IntegrationEventNameAttribute>()?.Name
            ?? throw new InvalidOperationException($"{type} needs [IntegrationEventName].");

    public Type TypeOf(string name)
        => _types.TryGetValue(name, out var type)
            ? type
            : throw new InvalidOperationException($"No integration event is called '{name}'.");
}
```

```csharp
services.AddSingleton(new IntegrationEventRegistry(typeof(CompanyCreatedIntegrationEvent).Assembly));
```

---

## Default: In-Process Publisher (Modular Monolith)

When you don't yet need a real broker, dispatch integration events directly to
local handlers. No RabbitMQ, no MassTransit, no infrastructure cost.

```csharp
// Integration event handler interface (in-process)
public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}

public sealed record IntegrationEventSubscription(
    string Consumer,
    Type EventType,
    Func<IServiceProvider, IIntegrationEvent, CancellationToken, Task> HandleAsync);

// Infrastructure — default implementation, no broker required
internal sealed class InProcessIntegrationEventPublisher(
    IServiceScopeFactory scopeFactory,
    IEnumerable<IntegrationEventSubscription> subscriptions) : IIntegrationEventPublisher
{
    public async Task PublishAsync(
        IIntegrationEvent integrationEvent,
        CancellationToken cancellationToken)
    {
        var handlers = subscriptions
            .Where(s => s.EventType == integrationEvent.GetType())
            .ToList();

        if (handlers.Count == 0)
        {
            // Returning here would mark the event as processed and lose it without anyone knowing.
            throw new InvalidOperationException($"No handler for {integrationEvent.GetType().Name}.");
        }

        // Run ALL handlers: one failure must not stop the others. The outbox retries the event,
        // and the inbox skips the handlers that already finished.
        List<Exception> failures = [];

        foreach (var handler in handlers)
        {
            try
            {
                // One scope per handler, so the unsaved changes of a failed one never reach the next.
                await using var scope = scopeFactory.CreateAsyncScope();
                await handler.HandleAsync(scope.ServiceProvider, integrationEvent, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                failures.Add(ex);
            }
        }

        if (failures.Count > 0)
            throw new AggregateException(failures);
    }
}
```

```csharp
public static class IntegrationEventHandlerRegistration
{
    // The only way to register a handler, so that none is left without its inbox.
    // The consumer name is stored in the inbox: never change it, even if the class is renamed or moved.
    public static IServiceCollection AddIntegrationEventHandler<TContext, TEvent, THandler>(
        this IServiceCollection services,
        string consumer)
        where TContext : DbContext
        where TEvent : IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        // With a repeated name, the second handler would find the event already claimed and never run.
        if (services.Any(s => s.ImplementationInstance is IntegrationEventSubscription other && other.Consumer == consumer))
            throw new InvalidOperationException($"There is already a consumer called '{consumer}'.");

        services.AddScoped<THandler>();
        services.TryAddScoped<Inbox<TContext>>();
        return services.AddSingleton(new IntegrationEventSubscription(
            consumer,
            typeof(TEvent),
            (provider, integrationEvent, cancellationToken) => provider
                .GetRequiredService<Inbox<TContext>>()
                .RunOnceAsync(
                    integrationEvent.Id,
                    consumer,
                    ct => provider.GetRequiredService<THandler>().HandleAsync((TEvent)integrationEvent, ct),
                    cancellationToken)));
    }
}
```

```csharp
// Registration (swap for a broker adapter when you're ready to scale)
services.AddScoped<IIntegrationEventPublisher, InProcessIntegrationEventPublisher>();

// In the module that reacts, with its own DbContext
services.AddIntegrationEventHandler<PersonnelDbContext, CompanyCreatedIntegrationEvent, CompanyCreatedHandler>(
    "personnel.create-default-config");
```

Switch to a broker adapter (see `references/transport-adapters.md`) only when you
need cross-process or cross-service delivery.

---

## Domain Event Infrastructure

### IDomainEventHandler Interface

```csharp
// App.Common
public interface IDomainEventHandler<in TDomainEvent>
    where TDomainEvent : IDomainEvent
{
    Task Handle(TDomainEvent domainEvent, CancellationToken cancellationToken);
}
```

### Domain Event Handler Example

```csharp
// Within the SAME module — Application layer
internal sealed class CompanyCreatedDomainEventHandler(IOutboxRepository outboxRepository)
    : IDomainEventHandler<CompanyCreatedDomainEvent>
{
    public Task Handle(CompanyCreatedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        // Saved by the SaveChanges that is running now, together with the company.
        outboxRepository.Add(new CompanyCreatedIntegrationEvent(
            domainEvent.Id,
            domainEvent.OccurredOnUtc,
            domainEvent.CompanyId.Value));

        return Task.CompletedTask;
    }
}
```

---

## Domain Event Dispatcher — SavingChangesAsync Interceptor

Domain events are dispatched BEFORE `SaveChanges` writes, via an EF Core `SaveChangesInterceptor`.
What the handlers add to the DbContext, such as the outbox row, is saved in the same transaction as
the aggregate: both exist or neither does. If a handler throws, nothing is saved.

```csharp
// Infrastructure — EF Core interceptor that dispatches domain events before the save
internal sealed class DomainEventsInterceptor(IServiceProvider serviceProvider) : SaveChangesInterceptor
{
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
            await DispatchDomainEventsAsync(eventData.Context, cancellationToken);

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    // The synchronous save would skip the events without any sign of it.
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
        => throw new NotSupportedException("Use SaveChangesAsync.");

    private async Task DispatchDomainEventsAsync(
        DbContext context,
        CancellationToken cancellationToken)
    {
        // A handler can change another aggregate and raise more events, so repeat until there are none.
        while (true)
        {
            var aggregates = context.ChangeTracker
                .Entries<IHasDomainEvents>()
                .Select(e => e.Entity)
                .Where(a => a.DomainEvents.Count > 0)
                .ToList();

            if (aggregates.Count == 0)
                return;

            var domainEvents = aggregates.SelectMany(a => a.DomainEvents).ToList();
            aggregates.ForEach(a => a.ClearDomainEvents());

            foreach (var domainEvent in domainEvents)
            {
                var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
                var handle = handlerType.GetMethod("Handle")!;

                // Same provider as the DbContext: the handlers write to the context that is being saved.
                foreach (var handler in serviceProvider.GetServices(handlerType))
                {
                    await (Task)handle.Invoke(
                        handler,
                        BindingFlags.DoNotWrapExceptions,
                        binder: null,
                        [domainEvent, cancellationToken],
                        culture: null)!;
                }
            }
        }
    }
}
```

```csharp
// Registration — scoped, so that it shares the DbContext's provider
services.AddScoped<DomainEventsInterceptor>();
services.AddDbContext<ApplicationDbContext>((sp, options) =>
{
    options.UseNpgsql(connectionString)
           .AddInterceptors(sp.GetRequiredService<DomainEventsInterceptor>());
});
```

---

## Outbox Pattern

### Outbox Table

```sql
CREATE TABLE outbox_messages (
    id UUID PRIMARY KEY,
    type VARCHAR(500) NOT NULL,
    content JSONB NOT NULL,
    occurred_on_utc TIMESTAMP WITH TIME ZONE NOT NULL,
    next_attempt_on_utc TIMESTAMP WITH TIME ZONE NOT NULL,
    processed_on_utc TIMESTAMP WITH TIME ZONE,
    attempts INTEGER NOT NULL,
    error TEXT
);

CREATE INDEX ix_outbox_unprocessed
    ON outbox_messages (occurred_on_utc)
    WHERE processed_on_utc IS NULL;
```

### OutboxMessage Entity

```csharp
public sealed class OutboxMessage
{
    public const int MaxAttempts = 10;

    public Guid Id { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public DateTimeOffset OccurredOnUtc { get; init; }
    public DateTimeOffset NextAttemptOnUtc { get; private set; }
    public DateTimeOffset? ProcessedOnUtc { get; private set; }
    public int Attempts { get; private set; }
    public string? Error { get; private set; }

    public static OutboxMessage From(IIntegrationEvent integrationEvent) => new()
    {
        Id = integrationEvent.Id,
        Type = IntegrationEventRegistry.NameOf(integrationEvent.GetType()),
        Content = JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType()),
        OccurredOnUtc = integrationEvent.OccurredOnUtc,
        NextAttemptOnUtc = integrationEvent.OccurredOnUtc
    };

    public void MarkAsProcessed(DateTimeOffset now)
    {
        ProcessedOnUtc = now;
        Error = null;
    }

    // Waits 2, 4, 8... seconds between attempts. After MaxAttempts the row stays unprocessed, with its
    // error, until a person fixes the cause and sets attempts back to 0.
    public void MarkAsFailed(string error, DateTimeOffset now)
    {
        Attempts++;
        Error = error;
        NextAttemptOnUtc = now.AddSeconds(Math.Pow(2, Attempts));
    }
}
```

### Outbox Repository

```csharp
public interface IOutboxRepository
{
    void Add(IIntegrationEvent integrationEvent);
    Task<IReadOnlyList<OutboxMessage>> GetPendingAsync(
        int batchSize, DateTimeOffset now, CancellationToken cancellationToken);
}

internal sealed class OutboxRepository(ApplicationDbContext context) : IOutboxRepository
{
    // Does not save: the row goes in the same SaveChanges as the business change.
    public void Add(IIntegrationEvent integrationEvent)
        => context.OutboxMessages.Add(OutboxMessage.From(integrationEvent));

    // FOR UPDATE SKIP LOCKED — prevents multiple instances from processing the same row.
    // Rows locked by another worker are skipped rather than blocked.
    // IMPORTANT: this query MUST be called inside an open transaction (BeginTransactionAsync).
    // PostgreSQL releases FOR UPDATE locks at the end of the current transaction; without an
    // explicit transaction each statement auto-commits, so the lock is released immediately
    // after the SELECT — before publish or mark calls — making the guard ineffective.
    public async Task<IReadOnlyList<OutboxMessage>> GetPendingAsync(
        int batchSize, DateTimeOffset now, CancellationToken cancellationToken)
    {
        return await context.OutboxMessages
            .FromSql($"""
                SELECT * FROM outbox_messages
                WHERE processed_on_utc IS NULL
                  AND attempts < {OutboxMessage.MaxAttempts}
                  AND next_attempt_on_utc <= {now}
                ORDER BY occurred_on_utc
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);
    }
}
```

### Outbox Processor

The processor depends on `IIntegrationEventPublisher` — NOT on any broker type.
It can run as a plain `BackgroundService` (simple) or as a Quartz.NET job
(`[DisallowConcurrentExecution]`) when you need cron control or concurrency guards.
See `references/scheduling.md` for the Quartz setup.

```csharp
// Scoped. Delivers one batch; whoever schedules it only decides when.
internal sealed class OutboxProcessor(
    ApplicationDbContext dbContext,
    IOutboxRepository outboxRepository,
    IIntegrationEventPublisher publisher,
    IntegrationEventRegistry registry,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger)
{
    private const int BatchSize = 20;

    public async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        // Open an explicit transaction so the FOR UPDATE SKIP LOCKED row-locks are
        // held for the full read-publish-mark cycle. Without this PostgreSQL releases
        // each lock immediately after the SELECT (auto-commit mode), allowing two
        // concurrent workers to read and double-publish the same batch.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var messages = await outboxRepository.GetPendingAsync(
            BatchSize, timeProvider.GetUtcNow(), cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                var integrationEvent = (IIntegrationEvent)JsonSerializer.Deserialize(
                    message.Content, registry.TypeOf(message.Type))!;

                await publisher.PublishAsync(integrationEvent, cancellationToken);
                message.MarkAsProcessed(timeProvider.GetUtcNow());
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                message.MarkAsFailed(ex.Message, timeProvider.GetUtcNow());

                // The last failure needs a person, so it must stand out: alert on Critical.
                logger.Log(
                    message.Attempts < OutboxMessage.MaxAttempts ? LogLevel.Error : LogLevel.Critical,
                    ex,
                    "Delivering {MessageId} ({MessageType}) failed, attempt {Attempt} of {MaxAttempts}",
                    message.Id, message.Type, message.Attempts, OutboxMessage.MaxAttempts);
            }
        }

        // If the app stops before this commit, the batch is delivered again. That is why consumers need the inbox.
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
```

```csharp
// Simple BackgroundService variant (no library dependency)
internal sealed class OutboxProcessorBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxProcessorBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // An exception that leaves ExecuteAsync stops the whole application by default.
                logger.LogError(ex, "Reading the outbox failed; retrying on the next tick");
            }
        }
    }
}
```

```csharp
// Registration
services.AddScoped<IOutboxRepository, OutboxRepository>();
services.AddScoped<OutboxProcessor>();
services.AddHostedService<OutboxProcessorBackgroundService>();
```

With `EnableRetryOnFailure`, EF Core rejects `BeginTransactionAsync` outside an execution strategy: wrap
the body of `ProcessBatchAsync` and of `RunOnceAsync` in `Database.CreateExecutionStrategy().ExecuteAsync(...)`,
and clear the change tracker at the start of each attempt.

---

## Idempotent Consumer (Inbox Pattern)

```sql
CREATE TABLE inbox_messages (
    event_id UUID NOT NULL,
    consumer VARCHAR(200) NOT NULL,
    processed_on_utc TIMESTAMP WITH TIME ZONE NOT NULL,
    PRIMARY KEY (event_id, consumer)
);
```

The key includes the consumer because one event can have several. With the event alone, the first
handler would make the others skip it.

```csharp
public sealed class InboxMessage
{
    public Guid EventId { get; init; }
    public string Consumer { get; init; } = string.Empty;
    public DateTimeOffset ProcessedOnUtc { get; init; }
}

// Runs a consumer once per event. The inbox row and the consumer's changes are saved in one transaction,
// so either both exist or neither does. TContext is the DbContext that the consumer writes to.
public sealed class Inbox<TContext>(TContext context, TimeProvider timeProvider)
    where TContext : DbContext
{
    public async Task RunOnceAsync(
        Guid eventId,
        string consumer,
        Func<CancellationToken, Task> handle,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // Claim the event BEFORE handling it. If another instance is handling it right now, PostgreSQL
        // waits for that transaction: committed means 0 rows here, rolled back means it is our turn.
        // The table name comes from the EF model, with the schema of the module. It is never user input.
        var table = context.Model.FindEntityType(typeof(InboxMessage))!.GetSchemaQualifiedTableName();
#pragma warning disable EF1002, S2077
        var claimed = await context.Database.ExecuteSqlRawAsync(
            $$"""
            INSERT INTO {{table}} (event_id, consumer, processed_on_utc)
            VALUES ({0}, {1}, {2})
            ON CONFLICT DO NOTHING
            """,
            [eventId, consumer, timeProvider.GetUtcNow()],
            cancellationToken);
#pragma warning restore EF1002, S2077

        if (claimed == 0)
            return; // Already processed — skip

        await handle(cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
```

- The inbox table lives in the CONSUMER's DbContext. In a modular monolith, each module has its own, in
  its schema, so map `InboxMessage` in every DbContext that consumes events.
- A consumer that sends a command must THROW when its `Result` is a failure. Returning normally commits
  the inbox row, and the event is never retried.
- Nothing inside may open another transaction on the same DbContext: check `Database.CurrentTransaction` first.
- It covers what the transaction covers. An email or an HTTP call cannot be rolled back: send the event
  ID as the provider's idempotency key, or accept a possible duplicate.

---

## Decision Tree

```
Side effect within same module?       → Domain Event (in-process)
Cross-module communication?           → Integration Event (write to Outbox, same tx)
Need guaranteed delivery?             → Outbox pattern (same transaction)
Need idempotent consumption?          → Inbox pattern (claim event + consumer in the same transaction)
Scheduled/recurring task?             → BackgroundService loop OR Quartz.NET/TickerQ job
One-off background task?              → BackgroundService or IHostedService
Long-running orchestration?           → Saga/process manager (transport-specific — see transport-adapters)
Need real broker (cross-process)?     → Plug in a broker adapter (see references/transport-adapters.md)
```

---

## Anti-Patterns

```
❌ Publishing integration events directly from handlers (without Outbox — dual-write problem)
❌ Domain events crossing module boundaries directly
❌ Business logic in event consumers (keep thin — delegate to handlers)
❌ Not handling poison messages (no limit of attempts, or no alert when it is reached)
❌ Assuming message order (distributed systems are unordered)
❌ Not implementing idempotency in consumers
❌ Using Thread.Sleep or Task.Delay for scheduling (use BackgroundService loop or Quartz)
❌ Forgetting [DisallowConcurrentExecution] on Quartz jobs
❌ Injecting IPublishEndpoint (MassTransit) into Outbox processor — use IIntegrationEventPublisher
❌ Using IBus.Publish (MassTransit) — bypasses the transactional outbox
```

---

## References

- [`references/transport-adapters.md`](references/transport-adapters.md) — MassTransit v8 + RabbitMQ setup, IConsumer adapter, idempotent consumer wrapper. Includes commercial-license note and Wolverine OSS alternative.
- [`references/scheduling.md`](references/scheduling.md) — Quartz.NET Outbox job, recurring cron jobs, TickerQ as a lighter alternative.
