// Template: How to test a FluentValidation validator.
// Drop into: tests/Modules/{Module}/{RootNamespace}.Modules.{Module}.UnitTests/Application/{Aggregate}/{Verb}{Aggregate}/{Verb}{Aggregate}CommandValidatorTests.cs
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//   {Module}        → PascalCase module name, e.g. Sales
//   {Aggregate}     → PascalCase aggregate name (singular), e.g. Order
//   {Verb}          → action verb, e.g. Create

using AwesomeAssertions;
using FluentValidation.TestHelper;
using NSubstitute;
using {RootNamespace}.Modules.{Module}.Application.{Aggregate}s.{Verb}{Aggregate};
using {RootNamespace}.Modules.{Module}.Infrastructure.Persistence;
using Xunit;

namespace {RootNamespace}.Modules.{Module}.UnitTests.Application.{Aggregate}s.{Verb}{Aggregate};

public sealed class {Verb}{Aggregate}CommandValidatorTests
{
    private readonly {Module}DbContext _db;
    private readonly {Verb}{Aggregate}CommandValidator _validator;

    public {Verb}{Aggregate}CommandValidatorTests()
    {
        // For sync rules, the DbContext is unused. For async rules with DB checks,
        // use an in-memory DbContext or a Testcontainers-backed fixture (see dotnet-testing).
        _db = Substitute.For<{Module}DbContext>();
        _validator = new {Verb}{Aggregate}CommandValidator(_db);
    }

    // -----------------------------------------------------------------------
    // Happy path — single test, kept short.
    // -----------------------------------------------------------------------

    [Fact]
    public void Should_pass_for_valid_command()
    {
        var command = new {Verb}{Aggregate}Command(
            CustomerId: Guid.NewGuid(),
            Reference: "ORD-001",
            Notes: null);

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    // -----------------------------------------------------------------------
    // Failure cases — one test per rule. Assert on the ERROR CODE, not the message.
    // Codes are stable; messages drift.
    // -----------------------------------------------------------------------

    [Fact]
    public void Should_fail_when_customer_id_is_empty()
    {
        var command = new {Verb}{Aggregate}Command(
            CustomerId: Guid.Empty,
            Reference: "ORD-001",
            Notes: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(c => c.CustomerId)
            .WithErrorCode("{Module}.{Aggregate}.CustomerId.Empty");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Should_fail_when_reference_is_empty(string value)
    {
        var command = new {Verb}{Aggregate}Command(
            CustomerId: Guid.NewGuid(),
            Reference: value,
            Notes: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(c => c.Reference)
            .WithErrorCode("{Module}.{Aggregate}.Reference.Empty");
    }

    [Fact]
    public void Should_fail_when_reference_is_too_long()
    {
        var command = new {Verb}{Aggregate}Command(
            CustomerId: Guid.NewGuid(),
            Reference: new string('A', 201),
            Notes: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(c => c.Reference)
            .WithErrorCode("{Module}.{Aggregate}.Reference.TooLong");
    }

    [Theory]
    [InlineData("ord-001")]      // lowercase
    [InlineData("ORD 001")]      // space
    [InlineData("ORD_001")]      // underscore
    public void Should_fail_when_reference_format_is_invalid(string value)
    {
        var command = new {Verb}{Aggregate}Command(
            CustomerId: Guid.NewGuid(),
            Reference: value,
            Notes: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(c => c.Reference)
            .WithErrorCode("{Module}.{Aggregate}.Reference.InvalidFormat");
    }

    [Fact]
    public void Should_fail_when_notes_are_too_long()
    {
        var command = new {Verb}{Aggregate}Command(
            CustomerId: Guid.NewGuid(),
            Reference: "ORD-001",
            Notes: new string('A', 1001));

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(c => c.Notes)
            .WithErrorCode("{Module}.{Aggregate}.Notes.TooLong");
    }

    [Fact]
    public void Should_accept_null_notes()
    {
        var command = new {Verb}{Aggregate}Command(
            CustomerId: Guid.NewGuid(),
            Reference: "ORD-001",
            Notes: null);

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(c => c.Notes);
    }

    // -----------------------------------------------------------------------
    // Async / DB-aware rules are best tested via integration tests with a
    // Testcontainers-backed DbContext (see dotnet-testing). Unit-testing them
    // with NSubstitute on DbSet<T> is fragile.
    // -----------------------------------------------------------------------
}
