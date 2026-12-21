using App.Template.Analyzers;

namespace App.Template.AnalyzerTests;

public sealed class SkippedTestAnalyzerTests
{
    private static string WithAttributes(string attributes) => $$"""
        using System;
        using Xunit;

        [AttributeUsage(AttributeTargets.Method)]
        public sealed class LaterAttribute : Attribute
        {
            public string? Skip { get; set; }
        }

        public class Sample
        {
            {{attributes}}
            public void Test(int value) => value.ToString();
        }
        """;

    [Theory]
    [InlineData("[Fact(Skip = \"later\")]")]
    [InlineData("[Theory(Skip = \"later\")] [InlineData(1)]")]
    [InlineData("[Theory] [InlineData(1, Skip = \"later\")]")]
    [InlineData("[Fact(DisplayName = \"A name\", Skip = \"later\")]")]
    public async Task ASkippedTest_IsAnError(string attributes)
    {
        string code = WithAttributes(attributes);
        string[] ids = await AnalyzerRunner.Ids<SkippedTestAnalyzer>(code);

        ids.Should().Equal("CONV006");
    }

    [Theory]
    [InlineData("[Fact]")]
    [InlineData("[Fact(DisplayName = \"A name\")]")]
    [InlineData("[Theory] [InlineData(1)]")]
    [InlineData("[Later(Skip = \"It is not a test attribute\")]")]
    public async Task ATestThatRuns_IsAllowed(string attributes)
    {
        string code = WithAttributes(attributes);
        string[] ids = await AnalyzerRunner.Ids<SkippedTestAnalyzer>(code);

        ids.Should().BeEmpty();
    }
}
