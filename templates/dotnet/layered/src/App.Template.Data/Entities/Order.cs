namespace App.Template.Data.Entities;

public sealed class Order
{
    public const int CustomerNameMaxLength = 200;

    public Guid Id { get; set; }

    public required string CustomerName { get; set; }

    public OrderStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
