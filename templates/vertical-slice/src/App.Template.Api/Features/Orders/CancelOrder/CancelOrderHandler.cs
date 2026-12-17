using App.Template.Api.Domain.Orders;
using App.Template.Api.Persistence;
using App.Template.Api.Results;
using Microsoft.EntityFrameworkCore;

namespace App.Template.Api.Features.Orders.CancelOrder;

public sealed class CancelOrderHandler(AppDbContext db)
{
    public async Task<Result> HandleAsync(Guid id, CancellationToken ct)
    {
        Order? order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(id));
        }

        Result result = order.Cancel();
        if (result.IsSuccess)
        {
            await db.SaveChangesAsync(ct);
        }

        return result;
    }
}
