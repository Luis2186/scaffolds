using App.Template.Modules.Orders.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Template.Modules.Orders.Persistence;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.CustomerName).HasMaxLength(Order.CustomerNameMaxLength);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);

        // PostgreSQL's xmin column detects two requests changing the same order.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
