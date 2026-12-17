using App.Template.Business.Results;
using App.Template.Data.Entities;
using App.Template.Data.Repositories;

namespace App.Template.Business.Orders;

/// <summary>
/// The rules live here, and the entity is plain data. That is the trade of this architecture:
/// quick to read while there are few rules, harder to protect once there are many.
/// </summary>
public sealed class OrderService(IOrderRepository orders, TimeProvider clock)
{
    public async Task<Guid> CreateAsync(CreateOrderRequest request, CancellationToken ct)
    {
        DateTimeOffset now = clock.GetUtcNow();
        Order order = new()
        {
            Id = Guid.CreateVersion7(now),
            CustomerName = request.CustomerName,
            Status = OrderStatus.Pending,
            CreatedAt = now,
        };

        orders.Add(order);
        await orders.SaveChangesAsync(ct);
        return order.Id;
    }

    public async Task<Result<OrderResponse>> GetAsync(Guid id, CancellationToken ct)
    {
        Order? order = await orders.FindAsync(id, ct);
        return order is null
            ? OrderErrors.NotFound(id)
            : new OrderResponse(order.Id, order.CustomerName, order.Status.ToString(), order.CreatedAt);
    }

    public Task<Result> ShipAsync(Guid id, CancellationToken ct) => MoveToAsync(id, OrderStatus.Shipped, ct);

    public Task<Result> CancelAsync(Guid id, CancellationToken ct) => MoveToAsync(id, OrderStatus.Cancelled, ct);

    private async Task<Result> MoveToAsync(Guid id, OrderStatus next, CancellationToken ct)
    {
        Order? order = await orders.FindAsync(id, ct);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(id));
        }

        switch (order.Status)
        {
            case OrderStatus.Shipped:
                return Result.Failure(OrderErrors.AlreadyShipped);
            case OrderStatus.Cancelled:
                return Result.Failure(OrderErrors.AlreadyCancelled);
            default:
                order.Status = next;
                await orders.SaveChangesAsync(ct);
                return Result.Success();
        }
    }
}
