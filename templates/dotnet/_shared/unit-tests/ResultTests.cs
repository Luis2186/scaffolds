using ResultsNamespace;

namespace App.Template.UnitTests;

public sealed class ResultTests
{
    private static readonly Error SomeError = new("Tests.Failed", "It failed.", ErrorType.Conflict);

    [Fact]
    public void Success_CarriesItsValue()
    {
        Result<int> result = 42;

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(42);
    }

    [Fact]
    public void Failure_CarriesItsErrorAndHasNoValue()
    {
        Result<int> result = SomeError;

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(SomeError);
        FluentActions.Invoking(() => result.Value).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Failure_WithoutAnError_IsNotAllowed() =>
        FluentActions.Invoking(() => Result.Failure(Error.None)).Should().Throw<ArgumentException>();
}
