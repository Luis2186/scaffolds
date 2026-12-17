// Example: full aggregate root for a Sales module's Order.
// Production code lives in: src/Modules/Sales/MyApp.Modules.Sales.Domain/Orders/
//
// Files in this example:
//   - OrderId.cs                        (strongly-typed ID)
//   - Order.cs                          (the aggregate root)
//   - OrderStatus.cs                    (smart-enum VO with transition rule)
//   - Events/OrderCreated.cs
//   - Events/OrderConfirmed.cs
//   - Events/OrderCancelled.cs
//   - Errors/OrderErrors.cs

// =====================================================================================
// OrderId.cs
// =====================================================================================

namespace MyApp.Modules.Sales.Domain.Orders;

public readonly record struct OrderId(Guid Value)
{
    public static OrderId New() => new(Guid.CreateVersion7());
    public static OrderId From(Guid value) => new(value);
    public override string ToString() => Value.ToString();
}

// =====================================================================================
// OrderStatus.cs  (smart-enum VO — has behavior CanTransitionTo)
// =====================================================================================

namespace MyApp.Modules.Sales.Domain.Orders;

public readonly record struct OrderStatus
{
    private OrderStatus(string value) => Value = value;

    public string Value { get; }

    public static OrderStatus Draft     => new("Draft");
    public static OrderStatus Confirmed => new("Confirmed");
    public static OrderStatus Cancelled => new("Cancelled");
    public static OrderStatus Shipped   => new("Shipped");

    public bool CanTransitionTo(OrderStatus next) =>
        (Value, next.Value) switch
        {
            ("Draft", "Confirmed")     => true,
            ("Draft", "Cancelled")     => true,
            ("Confirmed", "Shipped")   => true,
            ("Confirmed", "Cancelled") => true,
            _                          => false
        };

    public override string ToString() => Value;
}

// =====================================================================================
// Events/OrderCreated.cs
// =====================================================================================

using MyApp.Modules.Sales.Domain.Customers;
using MyApp.SharedKernel.Domain;

namespace MyApp.Modules.Sales.Domain.Orders.Events;

public sealed record OrderCreated(
    OrderId OrderId,
    CustomerId CustomerId,
    DateTimeOffset OccurredOn,
    Guid Id = default) : IDomainEvent
{
    public Guid Id { get; } = Id == default ? Guid.NewGuid() : Id;
}

// =====================================================================================
// Events/OrderConfirmed.cs
// =====================================================================================

namespace MyApp.Modules.Sales.Domain.Orders.Events;

public sealed record OrderConfirmed(
    OrderId OrderId,
    DateTimeOffset OccurredOn,
    Guid Id = default) : IDomainEvent
{
    public Guid Id { get; } = Id == default ? Guid.NewGuid() : Id;
}

// =====================================================================================
// Events/OrderCancelled.cs
// =====================================================================================

namespace MyApp.Modules.Sales.Domain.Orders.Events;

public sealed record OrderCancelled(
    OrderId OrderId,
    string Reason,
    DateTimeOffset OccurredOn,
    Guid Id = default) : IDomainEvent
{
    public Guid Id { get; } = Id == default ? Guid.NewGuid() : Id;
}

// =====================================================================================
// Errors/OrderErrors.cs
// =====================================================================================

using MyApp.SharedKernel.Application;

namespace MyApp.Modules.Sales.Domain.Orders.Errors;

public static class OrderErrors
{
    public static Error NotFound(Guid id) => new(
        "Sales.Order.NotFound",
        $"Order '{id}' was not found.",
        ErrorType.NotFound);

    public static Error NotFound(OrderId id) => NotFound(id.Value);

    public static Error ReferenceAlreadyTaken(string reference) => new(
        "Sales.Order.ReferenceAlreadyTaken",
        $"Order reference '{reference}' is already in use for this customer.",
        ErrorType.Conflict);

    public static Error InvalidStatusTransition(OrderStatus from, OrderStatus to) => new(
        "Sales.Order.InvalidStatusTransition",
        $"Cannot transition order status from '{from}' to '{to}'.",
        ErrorType.Problem);

    public static readonly Error CannotModifyConfirmedOrder = new(
        "Sales.Order.CannotModifyConfirmedOrder",
        "Confirmed orders cannot be modified.",
        ErrorType.Problem);
}

// =====================================================================================
// Order.cs  (the aggregate root)
// =====================================================================================

using MyApp.Modules.Sales.Domain.Customers;
using MyApp.Modules.Sales.Domain.Orders.Errors;
using MyApp.Modules.Sales.Domain.Orders.Events;
using MyApp.SharedKernel.Application;
using MyApp.SharedKernel.Domain;

namespace MyApp.Modules.Sales.Domain.Orders;

public sealed class Order : AggregateRoot<OrderId>
{
    // EF Core needs a parameterless constructor. Kept private.
    private Order() { }

    private Order(
        OrderId id,
        CustomerId customerId,
        string reference,
        string? notes,
        OrderStatus status,
        DateTimeOffset createdAt) : base(id)
    {
        CustomerId = customerId;
        Reference = reference;
        Notes = notes;
        Status = status;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public CustomerId CustomerId { get; private set; }
    public string Reference { get; private set; } = string.Empty;
    public string? Notes { get; private set; }
    public OrderStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Order Create(
        CustomerId customerId,
        string reference,
        string? notes,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        if (reference.Length > 200)
            throw new ArgumentOutOfRangeException(nameof(reference), "Reference exceeds 200 characters.");

        var order = new Order(
            OrderId.New(),
            customerId,
            reference.Trim(),
            notes?.Trim(),
            OrderStatus.Draft,
            now);

        order.RaiseEvent(new OrderCreated(order.Id, order.CustomerId, now));
        return order;
    }

    public Result UpdateNotes(string? newNotes, DateTimeOffset now)
    {
        if (Status != OrderStatus.Draft)
            return OrderErrors.CannotModifyConfirmedOrder;

        Notes = newNotes?.Trim();
        UpdatedAt = now;
        return Result.Success();
    }

    public Result Confirm(DateTimeOffset now)
    {
        if (!Status.CanTransitionTo(OrderStatus.Confirmed))
            return OrderErrors.InvalidStatusTransition(Status, OrderStatus.Confirmed);

        Status = OrderStatus.Confirmed;
        UpdatedAt = now;
        RaiseEvent(new OrderConfirmed(Id, now));
        return Result.Success();
    }

    public Result Cancel(string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (!Status.CanTransitionTo(OrderStatus.Cancelled))
            return OrderErrors.InvalidStatusTransition(Status, OrderStatus.Cancelled);

        Status = OrderStatus.Cancelled;
        UpdatedAt = now;
        RaiseEvent(new OrderCancelled(Id, reason.Trim(), now));
        return Result.Success();
    }
}
