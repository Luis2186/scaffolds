using App.Template.SharedKernel.Messaging;

namespace App.Template.Modules.Orders.Contracts;

[IntegrationEventName("orders.order-cancelled")]
public sealed record OrderCancelledIntegrationEvent(
    Guid EventId, Guid OrderId, string CustomerName, DateTimeOffset OccurredOn) : IIntegrationEvent;
