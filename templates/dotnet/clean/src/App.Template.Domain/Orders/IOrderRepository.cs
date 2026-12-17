namespace App.Template.Domain.Orders;

/// <summary>Defined here and implemented in Infrastructure: the dependency points inward.</summary>
public interface IOrderRepository
{
    Task<Order?> FindAsync(Guid id, CancellationToken ct);

    void Add(Order order);

    Task SaveChangesAsync(CancellationToken ct);
}
