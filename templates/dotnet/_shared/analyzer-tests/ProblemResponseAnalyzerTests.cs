using App.Template.Analyzers;

namespace App.Template.AnalyzerTests;

public sealed class ProblemResponseAnalyzerTests
{
    private static string InClass(string typeName, string statement) => $$"""
        using Microsoft.AspNetCore.Http;

        public static class {{typeName}}
        {
            public static object Build() => {{statement}};
        }
        """;

    [Theory]
    [InlineData("Results.Problem()")]
    [InlineData("Results.ValidationProblem()")]
    [InlineData("TypedResults.Problem()")]
    [InlineData("TypedResults.ValidationProblem()")]
    public async Task AProblemResponse_OutsideResultExtensions_IsAnError(string statement)
    {
        string code = InClass("InvoiceEndpoints", statement);
        string[] ids = await AnalyzerRunner.Ids<ProblemResponseAnalyzer>(code);

        ids.Should().Equal("CONV002");
    }

    [Theory]
    [InlineData("TypedResults.Problem()")]
    [InlineData("Results.ValidationProblem()")]
    public async Task AProblemResponse_InResultExtensions_IsAllowed(string statement)
    {
        string code = InClass("ResultExtensions", statement);
        string[] ids = await AnalyzerRunner.Ids<ProblemResponseAnalyzer>(code);

        ids.Should().BeEmpty();
    }

    [Fact]
    public async Task AProblemResponse_InATypeNestedInResultExtensions_IsAllowed()
    {
        const string code = """
            using Microsoft.AspNetCore.Http;

            public static class ResultExtensions
            {
                public sealed class Helper
                {
                    public object Build() => TypedResults.Problem();
                }
            }
            """;

        string[] ids = await AnalyzerRunner.Ids<ProblemResponseAnalyzer>(code);

        ids.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Results.Ok()")]
    [InlineData("TypedResults.Ok()")]
    public async Task OtherResponses_AreAllowedEverywhere(string statement)
    {
        string code = InClass("InvoiceEndpoints", statement);
        string[] ids = await AnalyzerRunner.Ids<ProblemResponseAnalyzer>(code);

        ids.Should().BeEmpty();
    }
}
