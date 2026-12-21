using App.Template.SharedKernel.Domain;
using App.Template.SharedKernel.Messaging;
using Microsoft.EntityFrameworkCore;

namespace App.Template.SharedKernel.Persistence;

/// <summary>
/// For modules that emit integration events. Saving writes the change and its events in one
/// transaction: either both exist or neither does.
/// </summary>
public abstract class OutboxDbContext(DbContextOptions options, string schema) : ModuleDbContext(options, schema)
{
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        MoveEventsToOutbox();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        MoveEventsToOutbox();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Decides which domain events leave the module. Return null for the ones that stay inside.</summary>
    protected abstract IIntegrationEvent? ToIntegrationEvent(IDomainEvent domainEvent);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<OutboxMessage>(message =>
        {
            message.ToTable("outbox_messages");
            message.Property(m => m.Id).ValueGeneratedNever();
            message.Property(m => m.Type).HasMaxLength(300);
            message.Property(m => m.Content).HasColumnType("jsonb");
            message.HasIndex(m => m.NextAttemptOn).HasFilter("processed_on IS NULL");
        });
    }

    private void MoveEventsToOutbox()
    {
        AggregateRoot[] aggregates = [.. ChangeTracker.Entries<AggregateRoot>().Select(e => e.Entity)];

        foreach (AggregateRoot aggregate in aggregates)
        {
            foreach (IDomainEvent domainEvent in aggregate.DomainEvents)
            {
                if (ToIntegrationEvent(domainEvent) is { } integrationEvent)
                {
                    OutboxMessage message = OutboxMessage.From(integrationEvent);
                    OutboxMessages.Add(message);
                }
            }

            aggregate.ClearDomainEvents();
        }
    }
}
