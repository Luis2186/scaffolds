// Template: strongly-typed identifier for an aggregate or entity.
// Drop into: src/Modules/{Module}/{RootNamespace}.Modules.{Module}.Domain/{Aggregate}/{Aggregate}Id.cs
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//   {Module}        → e.g. Sales
//   {Aggregate}     → e.g. Order (singular)

namespace {RootNamespace}.Modules.{Module}.Domain.{Aggregate}s;

public readonly record struct {Aggregate}Id(Guid Value)
{
    public static {Aggregate}Id New() => new(Guid.CreateVersion7());

    public static {Aggregate}Id From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}

// =====================================================================================
// EF Core configuration snippet (lives in Infrastructure/Persistence/EntityConfigurations).
// Repeat this property block for every strongly-typed ID column on the entity.
// The column type is provider-specific — see the database/EF skill for your provider.
// =====================================================================================
//
// builder.Property(x => x.Id)
//     .HasConversion(
//         id => id.Value,
//         v => {Aggregate}Id.From(v))
//     .HasColumnName("id")
//     .ValueGeneratedNever()
//     .IsRequired();
//
// builder.HasKey(x => x.Id).HasName("pk_{table_name}");
