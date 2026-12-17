using App.Template.Business.Orders;
using App.Template.Business.Results;
using App.Template.Data.Entities;
using App.Template.Data.Repositories;
using NSubstitute;

namespace App.Template.UnitTests;

public sealed class OrderServiceTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly OrderService _service;

    public OrderServiceTests() => _service = new OrderService(_orders, TimeProvider.System);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cancel_PendingOrder_CancelsAndSaves()
    {
        Order order = GivenOrder(OrderStatus.Pending);

        Result result = await _service.CancelAsync(order.Id, Ct);

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
        await _orders.Received(1).SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Cancel_ShippedOrder_FailsWithoutSaving()
    {
        Order order = GivenOrder(OrderStatus.Shipped);

        Result result = await _service.CancelAsync(order.Id, Ct);

        result.Error.Should().Be(OrderErrors.AlreadyShipped);
        order.Status.Should().Be(OrderStatus.Shipped);
        await _orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ship_CancelledOrder_FailsWithoutSaving()
    {
        Order order = GivenOrder(OrderStatus.Cancelled);

        Result result = await _service.ShipAsync(order.Id, Ct);

        result.Error.Should().Be(OrderErrors.AlreadyCancelled);
        await _orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private Order GivenOrder(OrderStatus status)
    {
        Order order = new() { Id = Guid.NewGuid(), CustomerName = "Ada", Status = status };
        _orders.FindAsync(order.Id, Ct).Returns(order);
        return order;
    }
}
