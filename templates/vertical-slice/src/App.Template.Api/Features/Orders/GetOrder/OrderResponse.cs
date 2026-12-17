namespace App.Template.Api.Features.Orders.GetOrder;

public sealed record OrderResponse(Guid Id, string CustomerName, string Status, DateTimeOffset CreatedAt);
