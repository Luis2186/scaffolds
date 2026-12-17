using App.Template.Modules.Orders.Domain;
using App.Template.Modules.Orders.Persistence;

namespace App.Template.Modules.Orders.Features.CreateOrder;

internal sealed class CreateOrderHandler(OrdersDbContext db, TimeProvider clock)
{
    public async Task<Guid> HandleAsync(CreateOrderCommand command, CancellationToken ct)
    {
        var order = Order.Create(command.CustomerName, clock.GetUtcNow());

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return order.Id;
    }
}
