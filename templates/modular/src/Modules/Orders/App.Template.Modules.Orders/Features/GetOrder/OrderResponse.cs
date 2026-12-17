namespace App.Template.Modules.Orders.Features.GetOrder;

internal sealed record OrderResponse(Guid Id, string CustomerName, string Status, DateTimeOffset CreatedAt);
