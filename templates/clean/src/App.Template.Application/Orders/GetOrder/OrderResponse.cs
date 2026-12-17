namespace App.Template.Application.Orders.GetOrder;

public sealed record OrderResponse(Guid Id, string CustomerName, string Status, DateTimeOffset CreatedAt);
