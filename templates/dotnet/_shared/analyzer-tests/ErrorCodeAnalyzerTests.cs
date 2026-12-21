using App.Template.Analyzers;

namespace App.Template.AnalyzerTests;

public sealed class ErrorCodeAnalyzerTests
{
    private static string WithStatement(string statement) => $$"""
        public static class Invoices
        {
            public static readonly Error Created = {{statement}};

            public static Error FromCode(string code) => new(code, "Any code that is not a constant is not checked.");
        }
        """;

    [Theory]
    [InlineData("new Error(\"notfound\", \"d\")")]
    [InlineData("new Error(\"Invoices\", \"d\")")]
    [InlineData("new Error(\"Invoices.not_found\", \"d\")")]
    [InlineData("new Error(\"Invoices.Not Found\", \"d\")")]
    [InlineData("new Error(\"invoices.NotFound\", \"d\")")]
    [InlineData("new(\"Invoices.Not.Found\", \"d\")")]
    [InlineData("new Error(Description: \"d\", Code: \"bad code\")")]
    public async Task ACodeThatIsNotEntitiesDotReason_IsAnError(string statement)
    {
        string code = WithStatement(statement);
        string[] ids = await AnalyzerRunner.Ids<ErrorCodeAnalyzer>(code);

        ids.Should().Equal("CONV003");
    }

    [Fact]
    public async Task ACodeInTheBaseConstructorOfAnError_IsChecked()
    {
        const string code = "public sealed record InvoiceError() : Error(\"bad code\", \"d\");";

        string[] ids = await AnalyzerRunner.Ids<ErrorCodeAnalyzer>(code);

        ids.Should().Equal("CONV003");
    }

    [Theory]
    [InlineData("new Error(\"Invoices.NotFound\", \"d\")")]
    [InlineData("new(\"Invoices.AlreadyPaid\", \"d\")")]
    [InlineData("new Error(Description: \"d\", Code: \"Invoices.V2\")")]
    [InlineData("new Error(\"\", \"No error has an empty code\")")]
    [InlineData("new Error(string.Empty, \"No error has an empty code\")")]
    [InlineData("new ValidationError(\"d\")")]
    public async Task ACodeThatIsEntitiesDotReason_OrEmpty_IsAllowed(string statement)
    {
        string code = WithStatement(statement);
        string[] ids = await AnalyzerRunner.Ids<ErrorCodeAnalyzer>(code);

        ids.Should().BeEmpty();
    }

    [Fact]
    public async Task AStringThatIsNotAnErrorCode_IsNotChecked()
    {
        const string code = """
            public static class Texts
            {
                public static readonly Uri Home = new("not a code");
            }
            """;

        string[] ids = await AnalyzerRunner.Ids<ErrorCodeAnalyzer>("using System;\n" + code);

        ids.Should().BeEmpty();
    }
}
