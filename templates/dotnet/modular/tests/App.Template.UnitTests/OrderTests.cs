using App.Template.Modules.Orders.Domain;
using App.Template.SharedKernel.Results;

namespace App.Template.UnitTests;

public sealed class OrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Cancel_PendingOrder_CancelsItAndRecordsTheEvent()
    {
        var order = Order.Create("Ada", Now);

        Result result = order.Cancel(Now);

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
        order.DomainEvents.Should().ContainSingle().Which.Should().Be(new OrderCancelled(order.Id, "Ada", Now));
    }

    [Fact]
    public void Cancel_ShippedOrder_FailsAndRecordsNothing()
    {
        var order = Order.Create("Ada", Now);
        order.Ship();

        Result result = order.Cancel(Now);

        result.Error.Should().Be(OrderErrors.AlreadyShipped);
        order.Status.Should().Be(OrderStatus.Shipped);
        order.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Ship_CancelledOrder_FailsAndChangesNothing()
    {
        var order = Order.Create("Ada", Now);
        order.Cancel(Now);

        Result result = order.Ship();

        result.Error.Should().Be(OrderErrors.AlreadyCancelled);
        order.Status.Should().Be(OrderStatus.Cancelled);
    }
}
