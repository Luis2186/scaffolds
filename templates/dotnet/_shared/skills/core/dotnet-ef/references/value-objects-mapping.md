# Value Object Mapping — OwnsOne / OwnsMany

Provider-neutral EF Core owned-entity patterns for mapping domain value objects
onto column groups in the same table (or a separate table). Domain modeling of
value objects (equality semantics, immutability, factory methods) belongs in
[dotnet-domain](../../dotnet-domain/SKILL.md) — this file covers the EF mapping side only.

---

## OwnsOne — single value object per entity

Maps a value object onto columns in the same row as the owning entity.

```csharp
// Domain value object.
public record Address(string Street, string City, string PostalCode, string Country);

// Owning entity.
public class Customer
{
    public Guid    Id      { get; private set; }
    public string  Name    { get; private set; } = null!;
    public Address Address { get; private set; } = null!;
}
```

```csharp
public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");
        builder.HasKey(c => c.Id);

        builder.OwnsOne(c => c.Address, address =>
        {
            // Column names in the customers table.
            address.Property(a => a.Street)     .HasColumnName("address_street")     .IsRequired();
            address.Property(a => a.City)       .HasColumnName("address_city")       .IsRequired();
            address.Property(a => a.PostalCode) .HasColumnName("address_postal_code").IsRequired();
            address.Property(a => a.Country)    .HasColumnName("address_country")    .IsRequired();
        });
    }
}
```

EF generates no extra table; all columns live in `customers`.

---

## OwnsOne to a separate table (table splitting)

When the value object is large or infrequently needed, map it to a separate table
while still maintaining the owned-entity relationship:

```csharp
builder.OwnsOne(c => c.Address, address =>
{
    address.ToTable("customer_addresses");  // own table, same PK as Customer
});
```

---

## OwnsMany — collection of value objects

Maps a collection of value objects to a dependent table.

```csharp
public record OrderLine(Guid ProductId, int Quantity, decimal UnitPrice);

public class Order
{
    public Guid Id { get; private set; }
    private readonly List<OrderLine> _lines = [];
    public IReadOnlyList<OrderLine> Lines => _lines.AsReadOnly();
}
```

```csharp
public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(o => o.Id);

        builder.OwnsMany(o => o.Lines, line =>
        {
            line.ToTable("order_lines");

            // Shadow FK back to Order.
            line.WithOwner().HasForeignKey("order_id");

            // Surrogate PK for the dependent table.
            line.Property<int>("id");
            line.HasKey("id");

            line.Property(l => l.ProductId) .HasColumnName("product_id") .IsRequired();
            line.Property(l => l.Quantity)  .HasColumnName("quantity")   .IsRequired();
            line.Property(l => l.UnitPrice) .HasColumnName("unit_price") .IsRequired();
        });
    }
}
```

---

## Common gotchas

| Gotcha | Fix |
|---|---|
| EF tries to create a migration for a view-mapped keyless entity that uses `OwnsOne` | Add `.HasNoKey()` — owned entities on keyless types are read-only |
| Null owned entity causes `NullReferenceException` | Call `builder.OwnsOne(...).IsRequired()` or initialize to a non-null default |
| `OwnsMany` navigation not populated after `SaveChanges` | Always reload via a fresh query; the in-memory graph may be stale |
| Shadow column names collide with existing columns | Explicitly set `HasColumnName` on every owned property |

---

## Cross-references

- Domain value object design (equality, immutability, factory) → [dotnet-domain](../../dotnet-domain/SKILL.md)
- Provider-specific column types for value object properties → [dotnet-postgres](../../dotnet-postgres/SKILL.md), [dotnet-oracle](../../dotnet-oracle/SKILL.md)
