#if (sample)
using App.Template.Data.Entities;
#endif
using Microsoft.EntityFrameworkCore;

namespace App.Template.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
#if (sample)
    public DbSet<Order> Orders => Set<Order>();

#endif
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
