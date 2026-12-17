using App.Template.Api.Domain.Orders;
using App.Template.Api.Persistence;
using App.Template.Api.Results;
using Microsoft.EntityFrameworkCore;

namespace App.Template.Api.Features.Orders.ShipOrder;

public sealed class ShipOrderHandler(AppDbContext db)
{
    public async Task<Result> HandleAsync(Guid id, CancellationToken ct)
    {
        Order? order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(id));
        }

        Result result = order.Ship();
        if (result.IsSuccess)
        {
            await db.SaveChangesAsync(ct);
        }

        return result;
    }
}
