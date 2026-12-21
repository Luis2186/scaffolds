using App.Template.Modules.Orders.Domain;

namespace App.Template.Modules.Orders.Features.GetOrder;

internal sealed record OrderResponse(Guid Id, string CustomerName, OrderStatus Status, DateTimeOffset CreatedAt);
