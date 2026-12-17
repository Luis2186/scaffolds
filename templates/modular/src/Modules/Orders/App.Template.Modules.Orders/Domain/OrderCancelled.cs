using App.Template.SharedKernel.Domain;

namespace App.Template.Modules.Orders.Domain;

internal sealed record OrderCancelled(Guid OrderId, string CustomerName, DateTimeOffset OccurredOn) : IDomainEvent;
