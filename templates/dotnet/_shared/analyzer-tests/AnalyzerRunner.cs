using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace App.Template.AnalyzerTests;

/// <summary>Compiles a snippet of C# and returns what one analyzer reports for it.</summary>
internal static class AnalyzerRunner
{
    /// <summary>Types that the snippets use: the ones of ASP.NET Core and of the Result pattern, reduced to what a rule looks at.</summary>
    private const string Prelude = """
        namespace Microsoft.AspNetCore.Http
        {
            public static class Results
            {
                public static object Problem() => new();
                public static object ValidationProblem() => new();
                public static object Ok() => new();
            }

            public static class TypedResults
            {
                public static object Problem() => new();
                public static object ValidationProblem() => new();
                public static object Ok() => new();
            }
        }

        public record Error(string Code, string Description);

        public sealed record ValidationError(string Description) : Error("Validation.Failed", Description);
        """;

    private static readonly Lazy<MetadataReference[]> References = new(LoadReferences);

    /// <summary>The compilation must be valid: a snippet with a typo would pass for the wrong reason.</summary>
    public static async Task<Diagnostic[]> Diagnose<TAnalyzer>(string code)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        SyntaxTree[] trees = [CSharpSyntaxTree.ParseText(Prelude), CSharpSyntaxTree.ParseText(code)];
        CSharpCompilation compilation = CSharpCompilation.Create(
            "Snippet",
            trees,
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        Diagnostic[] compilerErrors = [.. compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error)];
        compilerErrors.Should().BeEmpty("the snippet must compile");

        ImmutableArray<Diagnostic> reported = await compilation
            .WithAnalyzers([new TAnalyzer()])
            .GetAnalyzerDiagnosticsAsync();
        return [.. reported];
    }

    /// <summary>The IDs reported for the snippet, in the order of the file.</summary>
    public static async Task<string[]> Ids<TAnalyzer>(string code)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        Diagnostic[] diagnostics = await Diagnose<TAnalyzer>(code);
        Array.Sort(diagnostics, (a, b) => a.Location.SourceSpan.Start.CompareTo(b.Location.SourceSpan.Start));
        return [.. diagnostics.Select(d => d.Id)];
    }

    /// <summary>A method body inside a class that has the members the snippets call.</summary>
    public static string InMethod(string body) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Diagnostics;
        using System.Linq;
        using System.Threading.Tasks;

        public sealed class Box
        {
            public int Value { get; set; }
        }

        public static class Sample
        {
            public static readonly int[] Items = [1, 2, 3];

            public static string? Name() => "name";

            public static int Sum(int a, int b) => a + b;

            public static int Average(int value) => value;

            public static int Total(int[] values) => values.Length;

            public static void Log(double value) => value.ToString();

            public static void Show(string? text) => text?.ToString();

            public static void Open(Uri uri) => uri.ToString();

            public static void Wrap(Box box) => box.ToString();

            public static void Apply(Func<int, int> function) => function.ToString();

            public static void Process(string value) => value.ToString();

            public static Task<string> FetchAsync() => Task.FromResult("data");

            public static async Task Run()
            {
                {{body}}
            }
        }
        """;

    private static MetadataReference[] LoadReferences()
    {
        string platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return [.. platformAssemblies.Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path))];
    }
}
