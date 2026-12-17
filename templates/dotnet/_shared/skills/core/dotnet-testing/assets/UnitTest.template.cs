// Template: unit test skeleton.
// Drop into the matching unit-test project under the SUT's folder path.
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//   {Module}        → e.g. Sales
//   {Aggregate}     → e.g. Order
//   {SUT}           → the type under test (entity or handler)

using AwesomeAssertions;   // Apache 2.0 fork of FluentAssertions v7
using Microsoft.Extensions.Time.Testing;   // FakeTimeProvider for time-controlled tests
using NSubstitute;
using {RootNamespace}.Modules.{Module}.Application.{Aggregate}s.Create{Aggregate};
using {RootNamespace}.Modules.{Module}.Domain.{Aggregate}s;
using {RootNamespace}.Modules.{Module}.UnitTests.Builders;
using {RootNamespace}.SharedKernel;
using Xunit;

namespace {RootNamespace}.Modules.{Module}.UnitTests.Application.{Aggregate}s.Create{Aggregate};

public sealed class Create{Aggregate}CommandHandlerTests
{
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly Create{Aggregate}CommandHandler _handler;

    public Create{Aggregate}CommandHandlerTests()
    {
        _handler = new Create{Aggregate}CommandHandler(/* db, repositories, _timeProvider, ... */);
    }

    [Fact]
    public async Task Should_ReturnSuccess_When_DataIsValid()
    {
        // Arrange
        var command = new Create{Aggregate}Command(/* ... */);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Should_ReturnConflict_When_DuplicateExists()
    {
        // Arrange
        var existing = {Aggregate}Builder.AnActive{Aggregate}().Build();
        var command = new Create{Aggregate}Command(/* ... using a value that collides with `existing` ... */);

        // ... seed existing into the SUT's collaborators

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Should_ReturnValidationError_When_RequiredFieldIsEmptyOrWhitespace(string value)
    {
        // Arrange
        var command = new Create{Aggregate}Command(/* ... using `value` for the required field ... */);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }
}
