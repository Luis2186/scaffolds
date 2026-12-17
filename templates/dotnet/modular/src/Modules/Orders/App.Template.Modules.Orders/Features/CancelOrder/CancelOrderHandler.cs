using App.Template.Modules.Orders.Domain;
using App.Template.Modules.Orders.Persistence;
using App.Template.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace App.Template.Modules.Orders.Features.CancelOrder;

internal sealed class CancelOrderHandler(OrdersDbContext db, TimeProvider clock)
{
    public async Task<Result> HandleAsync(Guid id, CancellationToken ct)
    {
        Order? order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(id));
        }

        Result result = order.Cancel(clock.GetUtcNow());
        if (result.IsSuccess)
        {
            await db.SaveChangesAsync(ct);
        }

        return result;
    }
}
