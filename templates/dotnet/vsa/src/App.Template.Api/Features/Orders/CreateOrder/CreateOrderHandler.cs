using App.Template.Api.Domain.Orders;
using App.Template.Api.Persistence;

namespace App.Template.Api.Features.Orders.CreateOrder;

public sealed class CreateOrderHandler(AppDbContext db, TimeProvider clock)
{
    public async Task<Guid> HandleAsync(CreateOrderCommand command, CancellationToken ct)
    {
        DateTimeOffset now = clock.GetUtcNow();
        var order = Order.Create(command.CustomerName, now);

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return order.Id;
    }
}
