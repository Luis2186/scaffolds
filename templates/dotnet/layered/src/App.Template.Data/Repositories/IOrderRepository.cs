using App.Template.Data.Entities;

namespace App.Template.Data.Repositories;

public interface IOrderRepository
{
    Task<Order?> FindAsync(Guid id, CancellationToken ct);

    void Add(Order order);

    Task SaveChangesAsync(CancellationToken ct);
}
