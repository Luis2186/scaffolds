using App.Template.Domain.Orders;
using App.Template.Domain.Results;

namespace App.Template.Application.Orders.CancelOrder;

public sealed class CancelOrderHandler(IOrderRepository orders)
{
    public async Task<Result> HandleAsync(Guid id, CancellationToken ct)
    {
        Order? order = await orders.FindAsync(id, ct);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(id));
        }

        Result result = order.Cancel();
        if (result.IsSuccess)
        {
            await orders.SaveChangesAsync(ct);
        }

        return result;
    }
}
