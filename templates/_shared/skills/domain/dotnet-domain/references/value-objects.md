# Value Objects

A value object is identified by its VALUES, not by an ID. Two `Email("ada@x.com")` instances are equal. Two `Money(100, "USD")` are equal. Value objects are immutable; mutation produces a new instance.

## Single-value VO pattern

```csharp
// Domain/Customers/Email.cs
namespace MyApp.Modules.Sales.Domain.Customers;

public sealed record Email
{
    private Email(string value) => Value = value;

    public string Value { get; }

    public static Result<Email> Create(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return EmailErrors.Empty;

        var trimmed = raw.Trim();
        if (trimmed.Length > 320)
            return EmailErrors.TooLong;

        if (!trimmed.Contains('@') || trimmed.StartsWith('@') || trimmed.EndsWith('@'))
            return EmailErrors.InvalidFormat;

        return new Email(trimmed.ToLowerInvariant());
    }

    public override string ToString() => Value;
}

public static class EmailErrors
{
    public static readonly Error Empty = new(
        "Email.Empty",
        "Email is required.",
        ErrorType.Validation);

    public static readonly Error TooLong = new(
        "Email.TooLong",
        "Email exceeds 320 characters.",
        ErrorType.Validation);

    public static readonly Error InvalidFormat = new(
        "Email.InvalidFormat",
        "Email format is invalid.",
        ErrorType.Validation);
}
```

Observations:
- `sealed record` gives equality, `GetHashCode`, `ToString` for free.
- Constructor is `private`. The ONLY way in is `Create(...)`, returning `Result<Email>`.
- The factory normalizes (`Trim`, `ToLowerInvariant`) — invariants enforced once at construction.
- Validation errors are typed `Error` instances from a sibling `XErrors` static class.

## Multi-value VO pattern

```csharp
// Domain/Customers/Address.cs
namespace MyApp.Modules.Sales.Domain.Customers;

public sealed record Address
{
    private Address(string street, string city, string postalCode, string country)
    {
        Street = street;
        City = city;
        PostalCode = postalCode;
        Country = country;
    }

    public string Street { get; }
    public string City { get; }
    public string PostalCode { get; }
    public string Country { get; }

    public static Result<Address> Create(string street, string city, string postalCode, string country)
    {
        if (string.IsNullOrWhiteSpace(street))
            return AddressErrors.InvalidStreet;
        if (string.IsNullOrWhiteSpace(city))
            return AddressErrors.InvalidCity;
        if (string.IsNullOrWhiteSpace(postalCode))
            return AddressErrors.InvalidPostalCode;
        if (string.IsNullOrWhiteSpace(country) || country.Length != 2)
            return AddressErrors.InvalidCountry;

        return new Address(
            street.Trim(),
            city.Trim(),
            postalCode.Trim().ToUpperInvariant(),
            country.Trim().ToUpperInvariant());
    }
}
```

Equality is automatic and includes ALL four properties.

## EF Core mapping: `ComplexProperty` is the default

`ComplexProperty` (EF Core 8+) is the recommended mapping for value objects in 2026. Microsoft has stated the intent for `ComplexProperty` to eventually replace `OwnsOne` for all VO scenarios.

```csharp
// Infrastructure/Persistence/EntityConfigurations/CustomerConfiguration.cs
internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id)
            .HasConversion(id => id.Value, v => CustomerId.From(v))
            .ValueGeneratedNever();

        // Single-value VO via ComplexProperty
        builder.ComplexProperty(c => c.Email, email =>
        {
            email.Property(e => e.Value)
                .HasColumnName("email")
                .HasMaxLength(320)
                .IsRequired();
        });
    }
}
```

For multi-value VOs the pattern is identical — declare each property inside the `ComplexProperty` block:

```csharp
builder.ComplexProperty(c => c.ShippingAddress, address =>
{
    address.Property(a => a.Street)
        .HasColumnName("shipping_street")
        .HasMaxLength(200)
        .IsRequired();

    address.Property(a => a.City)
        .HasColumnName("shipping_city")
        .HasMaxLength(100)
        .IsRequired();

    address.Property(a => a.PostalCode)
        .HasColumnName("shipping_postal_code")
        .HasMaxLength(20)
        .IsRequired();

    address.Property(a => a.Country)
        .HasColumnName("shipping_country")
        .HasMaxLength(2)
        .IsRequired();
});
```

Provider-specific column types (e.g. `VARCHAR2(N CHAR)`, `TIMESTAMP(7) WITH TIME ZONE`, `RAW(16)`) are documented in the matching EF provider skill (e.g. `dotnet-oracle` for Oracle, `dotnet-postgres` for PostgreSQL).

### When `OwnsOne` is still required

`ComplexProperty` has hard limitations as of EF Core 8/9 — use `OwnsOne` (or `OwnsMany`) in any of these cases:

| Limitation | Detail |
|---|---|
| **Nullable VOs** | `ComplexProperty` cannot be nullable. If a VO is optional (`ShippingAddress?`), you MUST use `OwnsOne`. |
| **Collections of VOs** | `ComplexProperty` does not support collections. Use `OwnsMany` with `ToTable(...)`. |
| **Queryable owned types** | `ComplexProperty` types cannot be queried independently. Use `OwnsOne(..., owned => owned.ToTable(...))` for a separate table. |
| **No independent PK / sharing** | Complex types have no identity and cannot be shared across entities. |
| **Change-tracking granularity** | `ComplexProperty` snapshots the entire type; individual nested-property changes are not tracked separately (affects audit trails). |

Document the reason in the configuration class:

```csharp
// Reason: collection of value objects — ComplexProperty does not support
// collections in current EF Core. Re-evaluate when the EF team ships collection support.
builder.OwnsMany(c => c.PhoneNumbers, phones =>
{
    phones.ToTable("customer_phones");
    phones.Property(p => p.Value).HasColumnName("number").HasMaxLength(30);
});
```

NEVER default to `OwnsOne` without a stated reason — `ComplexProperty` is the default.

## Smart-enum-like VOs (use sparingly)

For finite-set types that carry behavior (predicates, allowed transitions), a `readonly record struct` value object is preferred over `Ardalis.SmartEnum` (external dep) or class-based smart enums.

```csharp
// Domain/Orders/OrderStatus.cs
namespace MyApp.Modules.Sales.Domain.Orders;

public readonly record struct OrderStatus
{
    private OrderStatus(string value) => Value = value;

    public string Value { get; }

    public static OrderStatus Draft     => new("Draft");
    public static OrderStatus Confirmed => new("Confirmed");
    public static OrderStatus Shipped   => new("Shipped");
    public static OrderStatus Cancelled => new("Cancelled");

    public bool CanTransitionTo(OrderStatus next) =>
        (Value, next.Value) switch
        {
            ("Draft",     "Confirmed") => true,
            ("Draft",     "Cancelled") => true,
            ("Confirmed", "Shipped")   => true,
            ("Confirmed", "Cancelled") => true,
            _                          => false
        };

    public static Result<OrderStatus> From(string raw) =>
        raw switch
        {
            "Draft"     => Draft,
            "Confirmed" => Confirmed,
            "Shipped"   => Shipped,
            "Cancelled" => Cancelled,
            _           => OrderStatusErrors.Unknown(raw)
        };

    public override string ToString() => Value;
}
```

When NOT to use this pattern (the common case):
- The type has NO behavior — just identity. Then a plain `enum` + `EnumToStringConverter` is simpler and correct.
- Types like `CustomerKind`, `PaymentMethod`, `Currency` (without transition rules) — all `enum`s, not smart VOs.

The rule: **default to `enum`. Promote to smart VO ONLY when behavior emerges.**

## EF mapping for smart-enum VOs

```csharp
builder.Property(o => o.Status)
    .HasConversion(
        status => status.Value,
        // Do NOT call From(value).Value here — From() returns Result<T>.
        // Calling .Value on a failure Result silently returns default or throws.
        // Use a direct switch that throws InvalidOperationException for unrecognized
        // DB values: fail loud at the DB boundary, not silently mid-materialisation.
        value => value switch
        {
            "Draft"     => OrderStatus.Draft,
            "Confirmed" => OrderStatus.Confirmed,
            "Shipped"   => OrderStatus.Shipped,
            "Cancelled" => OrderStatus.Cancelled,
            _           => throw new InvalidOperationException(
                               $"Unknown OrderStatus value in database: '{value}'")
        })
    .HasColumnName("status")
    .HasMaxLength(20)
    .HasDefaultValue(OrderStatus.Draft)
    .IsRequired();

builder.ToTable(t =>
    t.HasCheckConstraint("ck_orders_status", "status IN ('Draft', 'Confirmed', 'Shipped', 'Cancelled')"));
```

## Equality, hashing, and `ToString`

`sealed record` gives all three for free.

For `readonly record struct`, equality includes ALL fields; you don't need to override anything.

Override `ToString` only when the default record representation (`Email { Value = ada@x.com }`) is not useful in logs/errors. For most VOs, returning `Value` directly is the right call.

## What NOT to do

- ❌ Public constructors on value objects.
- ❌ Mutable properties (`{ get; set; }`) on a VO.
- ❌ Validation in the constructor body via `throw`. Use `Create(...)` returning `Result<T>`.
- ❌ Defaulting to `OwnsOne` without a documented reason `ComplexProperty` does not support the case.
- ❌ Returning `string` from a method when an `Email` or `Reference` VO would carry the meaning.
- ❌ A "wrapper" VO with no validation and no behavior — that's primitive obsession in disguise.
