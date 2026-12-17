using OrdersNamespace;
using ResultsNamespace;

namespace App.Template.UnitTests;

public sealed class OrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Cancel_PendingOrder_CancelsIt()
    {
        var order = Order.Create("Ada", Now);

        Result result = order.Cancel();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public void Cancel_ShippedOrder_FailsAndChangesNothing()
    {
        var order = Order.Create("Ada", Now);
        order.Ship();

        Result result = order.Cancel();

        result.Error.Should().Be(OrderErrors.AlreadyShipped);
        order.Status.Should().Be(OrderStatus.Shipped);
    }

    [Fact]
    public void Ship_CancelledOrder_FailsAndChangesNothing()
    {
        var order = Order.Create("Ada", Now);
        order.Cancel();

        Result result = order.Ship();

        result.Error.Should().Be(OrderErrors.AlreadyCancelled);
        order.Status.Should().Be(OrderStatus.Cancelled);
    }
}
