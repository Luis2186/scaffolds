using App.Template.SharedKernel.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace App.Template.SharedKernel.Messaging;

public static class MessagingExtensions
{
    /// <summary>Publishes the outbox of a module. Call it in modules that emit integration events.</summary>
    public static IServiceCollection AddOutbox<TContext>(this IServiceCollection services)
        where TContext : OutboxDbContext
    {
        services.AddHealthChecks()
            .AddCheck<OutboxHealthCheck<TContext>>($"outbox-{typeof(TContext).Name}", HealthStatus.Degraded);
        return services.AddHostedService<OutboxProcessor<TContext>>();
    }

    public static IServiceCollection AddIntegrationEventHandler<TEvent, THandler>(this IServiceCollection services)
        where TEvent : IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        services.TryAddScoped<THandler>();
        return services.AddSingleton(new IntegrationEventSubscription(
            IntegrationEventName.Of(typeof(TEvent)),
            typeof(TEvent),
            (provider, integrationEvent, ct) =>
                provider.GetRequiredService<THandler>().HandleAsync((TEvent)integrationEvent, ct)));
    }
}
