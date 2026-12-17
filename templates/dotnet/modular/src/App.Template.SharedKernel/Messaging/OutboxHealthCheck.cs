using App.Template.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace App.Template.SharedKernel.Messaging;

/// <summary>
/// Reports the events that ran out of attempts. Degraded and not unhealthy: the API can still answer,
/// so it must not be taken out of service.
/// </summary>
internal sealed class OutboxHealthCheck<TContext>(TContext db) : IHealthCheck
    where TContext : OutboxDbContext
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        int exhausted = await db.OutboxMessages.CountAsync(
            m => m.ProcessedOn == null && m.Attempts >= OutboxMessage.MaxAttempts, cancellationToken);

        return exhausted == 0
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Degraded($"{exhausted} events in {db.Schema}.outbox_messages ran out of attempts.");
    }
}
