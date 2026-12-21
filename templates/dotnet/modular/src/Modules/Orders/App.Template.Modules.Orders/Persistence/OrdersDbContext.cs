using App.Template.Modules.Orders.Contracts;
using App.Template.Modules.Orders.Domain;
using App.Template.SharedKernel.Domain;
using App.Template.SharedKernel.Messaging;
using App.Template.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;

namespace App.Template.Modules.Orders.Persistence;

internal sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options)
    : OutboxDbContext(options, SchemaName)
{
    public const string SchemaName = "orders";

    public DbSet<Order> Orders => Set<Order>();

    protected override IIntegrationEvent? ToIntegrationEvent(IDomainEvent domainEvent) => domainEvent switch
    {
        OrderCancelled e => Cancelled(e),
        _ => null,
    };

    private static OrderCancelledIntegrationEvent Cancelled(OrderCancelled domainEvent)
    {
        Guid eventId = Guid.CreateVersion7(domainEvent.OccurredOn);
        return new(eventId, domainEvent.OrderId, domainEvent.CustomerName, domainEvent.OccurredOn);
    }
}
