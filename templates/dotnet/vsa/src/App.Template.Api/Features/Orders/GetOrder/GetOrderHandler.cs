using App.Template.Api.Domain.Orders;
using App.Template.Api.Persistence;
using App.Template.Api.Results;
using Microsoft.EntityFrameworkCore;

namespace App.Template.Api.Features.Orders.GetOrder;

/// <summary>A query: it reads only the columns it returns and never loads the entity.</summary>
public sealed class GetOrderHandler(AppDbContext db)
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
