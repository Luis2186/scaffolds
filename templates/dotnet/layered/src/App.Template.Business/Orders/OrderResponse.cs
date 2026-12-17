namespace App.Template.Business.Orders;

public sealed record OrderResponse(Guid Id, string CustomerName, string Status, DateTimeOffset CreatedAt);
