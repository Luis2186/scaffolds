using App.Template.Domain.Orders;

namespace App.Template.Application.Orders.GetOrder;

public sealed record OrderResponse(Guid Id, string CustomerName, OrderStatus Status, DateTimeOffset CreatedAt);
