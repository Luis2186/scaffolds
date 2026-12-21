using App.Template.Domain.Orders;

namespace App.Template.Application.Orders.CreateOrder;

public sealed class CreateOrderHandler(IOrderRepository orders, TimeProvider clock)
{
    public async Task<Guid> HandleAsync(CreateOrderCommand command, CancellationToken ct)
    {
        DateTimeOffset now = clock.GetUtcNow();
        var order = Order.Create(command.CustomerName, now);

        orders.Add(order);
        await orders.SaveChangesAsync(ct);
        return order.Id;
    }
}
