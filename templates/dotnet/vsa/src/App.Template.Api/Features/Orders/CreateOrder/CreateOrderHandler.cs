using App.Template.Api.Domain.Orders;
using App.Template.Api.Persistence;

namespace App.Template.Api.Features.Orders.CreateOrder;

public sealed class CreateOrderHandler(AppDbContext db, TimeProvider clock)
{
    public async Task<Guid> HandleAsync(CreateOrderCommand command, CancellationToken ct)
    {
        var order = Order.Create(command.CustomerName, clock.GetUtcNow());

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return order.Id;
    }
}
