using App.Template.Domain.Orders;
using App.Template.Domain.Results;

namespace App.Template.Application.Orders.GetOrder;

public sealed class GetOrderHandler(IOrderRepository orders)
{
    public async Task<Result<OrderResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        Order? order = await orders.FindAsync(id, ct);
        return order is null
            ? OrderErrors.NotFound(id)
            : new OrderResponse(order.Id, order.CustomerName, order.Status.ToString(), order.CreatedAt);
    }
}
