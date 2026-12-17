using App.Template.Application.Orders.CancelOrder;
using App.Template.Domain.Orders;
using App.Template.Domain.Results;
using NSubstitute;

namespace App.Template.UnitTests;

public sealed class CancelOrderHandlerTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PendingOrder_IsSaved()
    {
        Order order = GivenOrder();

        Result result = await new CancelOrderHandler(_orders).HandleAsync(order.Id, Ct);

        result.IsSuccess.Should().BeTrue();
        await _orders.Received(1).SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task ShippedOrder_IsNotSaved()
    {
        Order order = GivenOrder();
        order.Ship();

        Result result = await new CancelOrderHandler(_orders).HandleAsync(order.Id, Ct);

        result.Error.Should().Be(OrderErrors.AlreadyShipped);
        await _orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private Order GivenOrder()
    {
        var order = Order.Create("Ada", DateTimeOffset.UnixEpoch);
        _orders.FindAsync(order.Id, Ct).Returns(order);
        return order;
    }
}
