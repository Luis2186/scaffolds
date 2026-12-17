# Unit Tests

Fast, deterministic, no I/O. Cover Domain entities, value objects, and Application handlers whose only dependency is an abstracted collaborator.

## Domain entity tests

Domain entities encode business invariants. The test surface is the public factory + behavior methods. NO mocks.

```csharp
// File: tests/Modules/Sales/MyApp.Modules.Sales.UnitTests/Domain/Orders/OrderTests.cs
namespace MyApp.Modules.Sales.UnitTests.Domain.Orders;

public sealed class OrderTests
{
    [Fact]
    public void Should_CreateOrderWithDomainEvent_When_DataIsValid()
    {
        var customerId = CustomerId.New();
        var now = DateTimeOffset.UtcNow;

        var order = Order.Create(customerId, "ORD-001", "Notes for order", now);

        order.CustomerId.Should().Be(customerId);
        order.Reference.Should().Be("ORD-001");
        order.Notes.Should().Be("Notes for order");
        order.CreatedAt.Should().Be(now);
        order.UpdatedAt.Should().Be(now);
        order.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<OrderCreated>();
    }

    [Fact]
    public void Should_UpdateReferenceAndTimestamp_When_UpdateReferenceIsCalled()
    {
        var order = OrderBuilder.AnActiveOrder().Build();
        var newReference = "ORD-002";
        var later = order.UpdatedAt.AddHours(1);

        order.UpdateReference(newReference, later);

        order.Reference.Should().Be(newReference);
        order.UpdatedAt.Should().Be(later);
    }

    [Fact]
    public void Should_Throw_When_UpdatingWithEmptyReference()
    {
        var order = OrderBuilder.AnActiveOrder().Build();

        var act = () => order.UpdateReference(string.Empty, DateTimeOffset.UtcNow);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("newReference");
    }
}
```

Observations:
- `internal sealed class` — visibility matches the project default. xUnit picks up classes automatically.
- The test class has the same folder path as the SUT (`Domain/Orders`).
- AAA structure separated by blank lines.
- Each test asserts ONE behavior, but AwesomeAssertions chains multiple property checks of that ONE outcome.

## Value object tests with `Theory` / `InlineData`

Value objects with validation typically have many edge cases. `Theory` cuts duplication:

```csharp
public sealed class EmailTests
{
    [Theory]
    [InlineData("user@example.com")]
    [InlineData("first.last+tag@sub.example.co")]
    public void Should_AcceptValidFormats(string raw)
    {
        var result = Email.Create(raw);

        result.IsSuccess.Should().BeTrue();
        result.Value.Value.Should().Be(raw);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Should_RejectEmptyOrWhitespace(string? raw)
    {
        var result = Email.Create(raw!);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(EmailErrors.Empty);
    }

    [Theory]
    [InlineData("no-at-sign")]
    [InlineData("user@")]
    [InlineData("@example.com")]
    public void Should_RejectInvalidFormats(string raw)
    {
        var result = Email.Create(raw);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(EmailErrors.InvalidFormat);
    }
}
```

`Theory` is for cases that share the SAME expected behavior with different inputs. NEVER use `Theory` to bundle unrelated tests — that defeats the readability gain.

## Handler unit tests with NSubstitute

Handlers whose dependencies are abstracted (`TimeProvider`, an external HTTP client, etc.) can be unit-tested with substitutes. If the only dependency is `DbContext`, prefer integration test.

```csharp
public sealed class CreateOrderCommandHandlerTests
{
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 5, 28, 10, 0, 0, TimeSpan.Zero));
    private readonly AppDbContext _db;
    private readonly CreateOrderCommandHandler _handler;

    public CreateOrderCommandHandlerTests()
    {
        // In-memory list-backed DbContext is NOT used; this constructor is for
        // tests that genuinely have no DB interaction. See integration tests
        // for handlers that touch the DbContext.
        _db = CreateInMemoryDbContext();   // see test-data.md if/when used
        _handler = new CreateOrderCommandHandler(_db, _timeProvider);
    }

    [Fact]
    public async Task Should_ReturnSuccess_When_ReferenceIsUnique()
    {
        var command = new CreateOrderCommand(CustomerId.New().Value, "ORD-001", null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();
    }
}
```

Reality check: most handlers touch the DbContext directly. Their tests are integration tests, not unit tests. The handler unit test above is the EXCEPTION, not the rule.

## NSubstitute patterns

```csharp
// Return setup
_repository
    .GetByIdAsync(Arg.Any<OrderId>(), Arg.Any<CancellationToken>())
    .Returns(order);

// Verify invocation
_repository.Received(1).Add(Arg.Any<Order>());
await _repository.Received(1).GetByIdAsync(orderId, Arg.Any<CancellationToken>());

// Verify NOT called
_repository.DidNotReceive().Add(Arg.Any<Order>());

// Argument matchers
_repository.Received(1).Add(Arg.Is<Order>(o => o.Reference == "ORD-001"));

// Return different values per call
_someService.NextValue().Returns(v1, v2, v3);
```

NSubstitute uses `Arg.Any<T>()`, `Arg.Is<T>(predicate)`, `Arg.Do<T>(action)`. Predicate matchers are powerful; use them to assert WHAT was passed, not just that a call happened.

## Assertions (AwesomeAssertions / FluentAssertions v7 patterns)

The convention is **AwesomeAssertions** — a community fork created at the FluentAssertions v7→v8 license-change boundary; the current package is v9.x (Apache 2.0). The API surface is identical to FluentAssertions v7, so every example below applies to both. Switch only the `using` directive (`using AwesomeAssertions;` instead of `using FluentAssertions;`). AwesomeAssertions receives ongoing updates while pinning FluentAssertions v7 freezes the codebase forever.


### Equality and references

```csharp
order.Reference.Should().Be("ORD-001");
order.Should().BeSameAs(originalReference);    // reference equality
orders.Should().HaveCount(3);
orders.Should().ContainSingle(o => o.Reference == "ORD-001");
orders.Should().BeEquivalentTo(expected, opts => opts.ExcludingMissingMembers());
```

### Collections

```csharp
events.Should().ContainSingle().Which.Should().BeOfType<OrderCreated>();
events.Should().HaveCount(2).And.ContainItemsAssignableTo<IDomainEvent>();
strings.Should().BeInAscendingOrder();
```

### Exceptions

```csharp
var act = () => order.UpdateReference(null!, DateTimeOffset.UtcNow);

act.Should().Throw<ArgumentException>()
   .WithParameterName("newReference")
   .WithMessage("*null or empty*");

var asyncAct = () => _handler.Handle(invalidCommand, default);
await asyncAct.Should().ThrowAsync<ValidationException>();
```

### Result pattern

```csharp
result.IsSuccess.Should().BeTrue();
result.Value.Should().Be(expectedId);

result.IsFailure.Should().BeTrue();
result.Error.Code.Should().Be("Sales.Order.ReferenceAlreadyTaken");
result.Error.Type.Should().Be(ErrorType.Conflict);
```

### Avoid `.Should().Be(true)` when more specific exists

```csharp
// Bad
result.IsSuccess.Should().Be(true);
list.Count.Should().Be(0);
str.Should().Be(null);

// Better
result.IsSuccess.Should().BeTrue();
list.Should().BeEmpty();
str.Should().BeNull();
```

The specific matcher produces a clearer failure message.

## What NOT to test at the unit level

- Reflection-driven framework behavior (EF model building, ASP.NET routing) — those belong to integration/functional tests.
- Logging output — log calls are observation, not behavior. Test them ONLY if a stakeholder depends on a specific log format.
- Configuration binding — `IOptions<T>` with `ValidateOnStart` is itself the test.
- `Equals` and `GetHashCode` of records — generated by the compiler.
- Getters and setters with no logic — testing the language.

The tests that pay off describe RULES of the domain. Tests that re-state the implementation pay nothing.
