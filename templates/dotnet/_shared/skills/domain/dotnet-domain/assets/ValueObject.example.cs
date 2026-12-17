// Examples: value object patterns.
// Production code lives in: src/Modules/{Module}/{RootNamespace}.Modules.{Module}.Domain/{Aggregate}/
//
// Three patterns shown:
//   - Single-value VO with validation        (Email)
//   - Multi-value VO with validation         (Address)
//   - Plain enum for finite-set type         (CustomerKind)

// =====================================================================================
// Single-value VO — Email
// =====================================================================================

using MyApp.SharedKernel.Application;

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

// EF Core configuration (lives in Infrastructure):
//
// builder.ComplexProperty(c => c.Email, email =>
// {
//     email.Property(e => e.Value)
//         .HasColumnName("email")
//         .HasMaxLength(320)
//         .IsRequired();
// });


// =====================================================================================
// Multi-value VO — Address
// =====================================================================================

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

public static class AddressErrors
{
    public static readonly Error InvalidStreet = new(
        "Address.InvalidStreet",
        "Street is required.",
        ErrorType.Validation);

    public static readonly Error InvalidCity = new(
        "Address.InvalidCity",
        "City is required.",
        ErrorType.Validation);

    public static readonly Error InvalidPostalCode = new(
        "Address.InvalidPostalCode",
        "Postal code is required.",
        ErrorType.Validation);

    public static readonly Error InvalidCountry = new(
        "Address.InvalidCountry",
        "Country must be a 2-letter ISO code.",
        ErrorType.Validation);
}

// EF Core configuration:
//
// builder.ComplexProperty(c => c.ShippingAddress, address =>
// {
//     address.Property(a => a.Street).HasColumnName("shipping_street").HasMaxLength(200).IsRequired();
//     address.Property(a => a.City).HasColumnName("shipping_city").HasMaxLength(100).IsRequired();
//     address.Property(a => a.PostalCode).HasColumnName("shipping_postal_code").HasMaxLength(20).IsRequired();
//     address.Property(a => a.Country).HasColumnName("shipping_country").HasMaxLength(2).IsRequired();
// });


// =====================================================================================
// Plain enum for finite-set type — CustomerKind
// =====================================================================================

namespace MyApp.Modules.Sales.Domain.Customers;

// Use a plain enum when the type carries IDENTITY only (no behavior).
// Persisted as a string via EnumToStringConverter (provider-specific).
public enum CustomerKind
{
    Individual,
    Business
}

// EF Core configuration:
//
// builder.Property(c => c.Kind)
//     .HasConversion(new EnumToStringConverter<CustomerKind>())
//     .HasColumnName("kind")
//     .HasMaxLength(20)
//     .HasDefaultValue(CustomerKind.Individual)
//     .IsRequired();
//
// builder.ToTable(t =>
//     t.HasCheckConstraint("ck_customers_kind", "kind IN ('Individual', 'Business')"));
