using App.Template.SharedKernel.Domain;
using App.Template.SharedKernel.Results;

namespace App.Template.Modules.Orders.Domain;

/// <summary>Owns its rules and records what happened. It does not know who reacts.</summary>
internal sealed class Order : AggregateRoot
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

    public Result Cancel(DateTimeOffset now)
    {
        Result result = MoveTo(OrderStatus.Cancelled);
        if (result.IsSuccess)
        {
            Raise(new OrderCancelled(Id, CustomerName, now));
        }

        return result;
    }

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
