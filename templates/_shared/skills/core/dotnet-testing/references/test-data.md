# Test Data

Three patterns, each with a clear use case. Mixing them is fine; using the wrong one creates noise.

## Builders — for tests that assert specific values

The Builder pattern is the default for entities used in assertions. Each test states ONLY the values it cares about; the builder fills in plausible defaults for the rest.

```csharp
// File: tests/Modules/Sales/MyApp.Modules.Sales.UnitTests/Builders/OrderBuilder.cs
namespace MyApp.Modules.Sales.UnitTests.Builders;

internal sealed class OrderBuilder
{
    private CustomerId _customerId = CustomerId.New();
    private string _reference = "ORD-DEFAULT";
    private string? _notes;
    private DateTimeOffset _createdAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static OrderBuilder AnActiveOrder() => new();

    public OrderBuilder ForCustomer(CustomerId customerId) { _customerId = customerId; return this; }
    public OrderBuilder WithReference(string reference) { _reference = reference; return this; }
    public OrderBuilder WithNotes(string? notes) { _notes = notes; return this; }
    public OrderBuilder CreatedAt(DateTimeOffset createdAt) { _createdAt = createdAt; return this; }

    public Order Build() => Order.Create(_customerId, _reference, _notes, _createdAt);
}
```

Usage:

```csharp
// Test cares only about the reference; everything else is plausible
var order = OrderBuilder.AnActiveOrder().WithReference("ORD-001").Build();

// Test cares about customer + creation time
var order = OrderBuilder
    .AnActiveOrder()
    .ForCustomer(customer.Id)
    .CreatedAt(new DateTimeOffset(2026, 5, 28, 10, 0, 0, TimeSpan.Zero))
    .Build();
```

### Builder rules

- Static factory method (`AnActiveOrder`, `ACancelledOrder`) names a canonical starting state.
- Defaults are PLAUSIBLE, not edge cases. A default `Reference = "ORD-DEFAULT"` is fine; `Reference = ""` is not (defaults should be valid).
- One builder per aggregate. NO `EntityBuilder<T>` generic — the asymmetry between aggregates makes that useless.
- Builders live under `Builders/` in the test project that uses them. Cross-test-project sharing of builders is rare and indicates a SharedKernel test project is needed.

### NEVER use the same builder for input AND expected

```csharp
// Bad — the builder hides asymmetries
var input = OrderBuilder.AnActiveOrder().WithReference("X").Build();
var expected = OrderBuilder.AnActiveOrder().WithReference("X").Build();
result.Should().BeEquivalentTo(expected);

// Good — build the expected from PRIMITIVE values, not from the builder
var input = OrderBuilder.AnActiveOrder().WithReference("X").Build();
result.Reference.Should().Be("X");
result.Status.Should().Be(OrderStatus.Draft);
result.CreatedAt.Should().Be(input.CreatedAt);
```

When the input AND expected come from the same builder, a bug in the builder silently makes both match the bug.

## Object Mothers — for canonical scenarios

When several tests need "the standard active customer" or "the cancelled order" with the SAME parameters, an Object Mother removes the repetition. The Mother is a static class with named factories:

```csharp
internal static class Mother
{
    public static Customer AnExistingCustomer() =>
        Customer.Create(
            id: CustomerId.From(Guid.Parse("00000000-0000-0000-0000-000000000001")),
            email: Email.Create("customer@app.test").Value,
            name: "Default Test Customer");

    public static User AnActiveUser(Guid? id = null) =>
        User.Create(
            id: UserId.From(id ?? Guid.NewGuid()),
            email: "test@app.internal",
            name: "Test User",
            createdAt: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    public static Order AnActiveOrder(CustomerId customerId, string reference = "ORD-001") =>
        Order.Create(customerId, reference, "Default test notes",
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
}
```

Usage:

```csharp
var customer = Mother.AnExistingCustomer();
var user = Mother.AnActiveUser();
var order = Mother.AnActiveOrder(customer.Id);
```

Mother methods are short, named after the scenario, and have FIXED IDs when the test needs to assert on the ID. They are a stable contract within the test project.

### Mother vs Builder

| Use Mother when | Use Builder when |
|---|---|
| The exact same entity reused across many tests | Each test varies one or two fields |
| Setup needs the same fixed ID across tests | The ID can be a fresh `Guid.NewGuid()` |
| Adding a field anywhere requires updating one place | Adding a field with a sensible default is fine |

Mothers + builders compose: a Mother method can internally use a builder with overrides.

## Bogus — for plausible bulk data

`Bogus.Faker<T>` generates realistic data without specifying each value. Use it for tests that need MANY entities and assert structural properties (counts, ordering, pagination).

```csharp
var fakeOrder = new Faker<Order>()
    .CustomInstantiator(f => Order.Create(
        CustomerId.New(),
        f.Commerce.Ean8(),
        f.Lorem.Sentence(),
        f.Date.PastOffset(1)));

var orders = fakeOrder.Generate(100);
```

Use Bogus when:
- Listing endpoints: test "page 3 returns the right slice".
- Search: test "filtering by reference substring matches the right subset".
- Performance smoke tests: test "list endpoint returns in under N ms with 1000 rows".

NEVER use Bogus for tests that assert SPECIFIC values — the generated data is non-deterministic across runs (set a seed if absolute determinism is needed).

### Seeded Bogus for determinism

```csharp
Randomizer.Seed = new Random(42);
var fakeOrder = new Faker<Order>(/* ... */);
```

Use a fixed seed when the test asserts on Bogus-generated values. Otherwise the test passes locally and fails on CI for no apparent reason.

## What data to NOT generate

- Strongly-typed IDs that need to round-trip through provider-specific binary columns: use `Guid.NewGuid()` consistently and let the value converter handle the storage.
- Timestamps that need to compare equal across boundaries: pin to specific `DateTimeOffset` values, NOT `DateTimeOffset.UtcNow` (which changes between Arrange and Assert).
- Test passwords / secrets: hardcoded strings like `"TestOnlyPassword_42"`. Never random strings — the test failure message is unreadable.

## Combining patterns

Builders for variation, Mothers for canonical setup, Bogus for bulk:

```csharp
[Fact]
public async Task Should_PaginateCorrectly_When_HundredOrdersExist()
{
    // Mother: the standard customer
    var customer = Mother.AnExistingCustomer();

    // Bogus: 100 fake orders for that customer
    var fake = new Faker<Order>().CustomInstantiator(f => Order.Create(
        customer.Id,
        f.Commerce.Ean8(),
        null,
        f.Date.PastOffset(1)));
    var orders = fake.Generate(100);

    // Builder: a specific known one for the assertion
    var known = OrderBuilder.AnActiveOrder().ForCustomer(customer.Id).WithReference("KNOWN-001").Build();
    orders.Add(known);

    await SeedAsync(customer, orders);

    // Act + Assert ...
}
```
