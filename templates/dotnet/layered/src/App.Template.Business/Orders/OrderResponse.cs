using App.Template.Data.Entities;

namespace App.Template.Business.Orders;

public sealed record OrderResponse(Guid Id, string CustomerName, OrderStatus Status, DateTimeOffset CreatedAt);
