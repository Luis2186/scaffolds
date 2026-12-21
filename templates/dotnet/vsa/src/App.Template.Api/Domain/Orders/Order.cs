using App.Template.Api.Results;

namespace App.Template.Api.Domain.Orders;

/// <summary>Owns its rules: nobody outside can put an order in an invalid state.</summary>
public sealed class Order
{
    public const int CustomerNameMaxLength = 200;

    private Order(Guid id, string customerName, OrderStatus status, DateTimeOffset createdAt)
    {
        Id = id;
        CustomerName = customerName;
        Status = status;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string CustomerName { get; private set; }

    public OrderStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Order Create(string customerName, DateTimeOffset now)
    {
        Guid id = Guid.CreateVersion7(now);
        return new(id, customerName, OrderStatus.Pending, now);
    }

    public Result Ship() => MoveTo(OrderStatus.Shipped);

    public Result Cancel() => MoveTo(OrderStatus.Cancelled);

    private Result MoveTo(OrderStatus next)
    {
        switch (Status)
        {
            case OrderStatus.Shipped:
                return Result.Failure(OrderErrors.AlreadyShipped);
            case OrderStatus.Cancelled:
                return Result.Failure(OrderErrors.AlreadyCancelled);
            default:
                Status = next;
                return Result.Success();
        }
    }
}
