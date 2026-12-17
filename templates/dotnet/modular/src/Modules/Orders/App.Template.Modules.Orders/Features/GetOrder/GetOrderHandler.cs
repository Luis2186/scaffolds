using App.Template.Modules.Orders.Domain;
using App.Template.Modules.Orders.Persistence;
using App.Template.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace App.Template.Modules.Orders.Features.GetOrder;

/// <summary>A query: it reads only the columns it returns and never loads the entity.</summary>
internal sealed class GetOrderHandler(OrdersDbContext db)
{
    public async Task<Result<OrderResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        OrderResponse? order = await db.Orders
            .Where(o => o.Id == id)
            .Select(o => new OrderResponse(o.Id, o.CustomerName, o.Status.ToString(), o.CreatedAt))
            .FirstOrDefaultAsync(ct);

        return order is null ? OrderErrors.NotFound(id) : order;
    }
}
