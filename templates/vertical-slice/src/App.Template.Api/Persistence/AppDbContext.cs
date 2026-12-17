#if (sample)
using App.Template.Api.Domain.Orders;
#endif
using Microsoft.EntityFrameworkCore;

namespace App.Template.Api.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
#if (sample)
    public DbSet<Order> Orders => Set<Order>();

#endif
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
