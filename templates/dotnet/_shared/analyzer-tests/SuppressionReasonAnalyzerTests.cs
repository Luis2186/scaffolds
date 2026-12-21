using App.Template.Analyzers;

namespace App.Template.AnalyzerTests;

public sealed class SuppressionReasonAnalyzerTests
{
    [Theory]
    [InlineData("#pragma warning disable CA1822")]
    [InlineData("#pragma warning disable CA1822 //")]
    [InlineData("#pragma warning disable CA1822 //   ")]
    [InlineData("#pragma warning disable")]
    public async Task APragmaWithoutAReason_IsAnError(string directive)
    {
        string code = $$"""
            public class Sample
            {
            {{directive}}
                public int Value() => 1;
            #pragma warning restore CA1822
            }
            """;

        string[] ids = await AnalyzerRunner.Ids<SuppressionReasonAnalyzer>(code);

        ids.Should().Equal("CONV004");
    }

    [Fact]
    public async Task APragmaWithAReasonOnTheSameLine_IsAllowed()
    {
        const string code = """
            public class Sample
            {
            #pragma warning disable CA1822 // The serializer calls it on an instance
                public int Value() => 1;
            #pragma warning restore CA1822
            }
            """;

        string[] ids = await AnalyzerRunner.Ids<SuppressionReasonAnalyzer>(code);

        ids.Should().BeEmpty();
    }

    [Fact]
    public async Task AReasonOnAnotherLine_IsNotBesideThePragma()
    {
        const string code = """
            public class Sample
            {
                // The serializer calls it on an instance
            #pragma warning disable CA1822
                public int Value() => 1;
            #pragma warning restore CA1822
            }
            """;

        string[] ids = await AnalyzerRunner.Ids<SuppressionReasonAnalyzer>(code);

        ids.Should().Equal("CONV004");
    }

    [Theory]
    [InlineData("[SuppressMessage(\"Design\", \"CA1822\")]")]
    [InlineData("[SuppressMessage(\"Design\", \"CA1822\", Justification = \"\")]")]
    [InlineData("[SuppressMessage(\"Design\", \"CA1822\", Justification = \"  \")]")]
    [InlineData("[UnconditionalSuppressMessage(\"Design\", \"CA1822\")]")]
    public async Task ASuppressMessageWithoutAJustification_IsAnError(string attribute)
    {
        string code = $$"""
            using System.Diagnostics.CodeAnalysis;

            public class Sample
            {
                {{attribute}}
                public int Value() => 1;
            }
            """;

        string[] ids = await AnalyzerRunner.Ids<SuppressionReasonAnalyzer>(code);

        ids.Should().Equal("CONV005");
    }

    [Fact]
    public async Task ASuppressMessageWithAJustification_IsAllowed()
    {
        const string code = """
            using System.Diagnostics.CodeAnalysis;

            public class Sample
            {
                [SuppressMessage("Design", "CA1822", Justification = "The serializer calls it on an instance")]
                public int Value() => 1;
            }
            """;

        string[] ids = await AnalyzerRunner.Ids<SuppressionReasonAnalyzer>(code);

        ids.Should().BeEmpty();
    }
}
