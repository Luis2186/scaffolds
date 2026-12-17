# Transport Adapters

Broker-specific implementations of `IIntegrationEventPublisher`.
All code here is **optional** — the core Outbox pattern works without any of it.

---

## License Notice

**MassTransit went commercial in v9 (2025).** v8 (`8.x`) remains free (Apache 2.0)
through end of 2026. Plan your migration accordingly. If you want a fully OSS
alternative with similar ergonomics, see the **Wolverine** section below.

---

## MassTransit v8 + RabbitMQ

### Setup

```csharp
// NuGet: MassTransit (8.x), MassTransit.RabbitMQ (8.x)
builder.Services.AddMassTransit(config =>
{
    config.SetKebabCaseEndpointNameFormatter();

    // Auto-register consumers from module assemblies
    config.AddConsumers(
        typeof(CompaniesModule).Assembly,
        typeof(PersonnelModule).Assembly);

    config.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration.GetConnectionString("RabbitMQ"));
        cfg.ConfigureEndpoints(context);
    });
});
```

### IIntegrationEventPublisher Adapter

Implement the core abstraction so the Outbox processor never references MassTransit directly.

```csharp
// Infrastructure — MassTransit adapter
internal sealed class MassTransitIntegrationEventPublisher : IIntegrationEventPublisher
{
    private readonly IPublishEndpoint _publishEndpoint;

    public MassTransitIntegrationEventPublisher(IPublishEndpoint publishEndpoint)
    {
        _publishEndpoint = publishEndpoint;
    }

    public async Task PublishAsync(
        IIntegrationEvent integrationEvent,
        CancellationToken cancellationToken)
    {
        // IPublishEndpoint routes through the transactional outbox when configured.
        // NEVER use IBus.Publish — it bypasses the outbox middleware.
        await _publishEndpoint.Publish(
            integrationEvent,
            integrationEvent.GetType(),
            cancellationToken);
    }
}

// Registration — replaces the in-process publisher
services.AddScoped<IIntegrationEventPublisher, MassTransitIntegrationEventPublisher>();
```

> **Rule**: always inject `IPublishEndpoint`, never `IBus`. `IBus.Publish` bypasses the
> MassTransit transactional outbox middleware if you have it configured.

### Idempotent Consumer (MassTransit)

Brokers deliver at least once. Run the work through the `Inbox` of `SKILL.md`, registered with
`services.AddScoped<Inbox<PersonnelDbContext>>()`:

```csharp
internal sealed class CompanyCreatedIntegrationEventConsumer(
    Inbox<PersonnelDbContext> inbox,
    ICommandHandler<InitializeCompanyPersonnelCommand> handler)
    : IConsumer<CompanyCreatedIntegrationEvent>
{
    public Task Consume(ConsumeContext<CompanyCreatedIntegrationEvent> context)
        => inbox.RunOnceAsync(
            context.Message.Id,
            "personnel.initialize-company", // stored in the inbox: never change it
            async ct =>
            {
                var result = await handler.Handle(
                    new InitializeCompanyPersonnelCommand(context.Message.CompanyId), ct);

                // Throwing undoes the inbox row, so the broker can deliver the event again.
                if (result.IsFailure)
                    throw new InvalidOperationException($"Initializing the company failed: {result.Error}");
            },
            context.CancellationToken);
}
```

---

## Wolverine (OSS Alternative)

[Wolverine](https://wolverine.netlify.app/) is a fully open-source (MIT) .NET messaging
and mediator framework by JasperFx. Key differences from MassTransit:

| Aspect | MassTransit v8 | Wolverine |
|---|---|---|
| License | Apache 2.0 (v8); commercial (v9+) | MIT |
| Mediator built-in | No | Yes (overlaps with a CQRS mediator) |
| Outbox built-in | Yes (native transactional outbox) | Yes (with Marten or EF Core) |
| Broker support | RabbitMQ, Azure SB, SQS, Kafka, etc. | RabbitMQ, Azure SB, SQS |
| Learning curve | Moderate | Moderate |

If you adopt Wolverine, implement `IIntegrationEventPublisher` to wrap `IMessageBus`
(Wolverine's publish interface), keeping the same contract for your Outbox processor.

```csharp
// Wolverine adapter
internal sealed class WolverineIntegrationEventPublisher : IIntegrationEventPublisher
{
    private readonly IMessageBus _bus;

    public WolverineIntegrationEventPublisher(IMessageBus bus) => _bus = bus;

    public Task PublishAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        => _bus.PublishAsync(integrationEvent).AsTask();
}
```

---

## Choosing a Broker

```
Start with in-process (default)  → Zero infrastructure, modular monolith
Need cross-service delivery?     → Add RabbitMQ or Azure Service Bus
Already on MassTransit v8?       → Stay on v8 until you evaluate v9 commercial cost
Greenfield, prefer OSS forever?  → Wolverine
Need Kafka?                      → MassTransit (Wolverine Kafka support is limited)
```
