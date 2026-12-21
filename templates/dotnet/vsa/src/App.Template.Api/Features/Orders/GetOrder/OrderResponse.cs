using App.Template.Api.Domain.Orders;

namespace App.Template.Api.Features.Orders.GetOrder;

public sealed record OrderResponse(Guid Id, string CustomerName, OrderStatus Status, DateTimeOffset CreatedAt);
