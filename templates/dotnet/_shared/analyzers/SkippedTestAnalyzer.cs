using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace App.Template.Analyzers;

/// <summary>
/// CONV006: a test is fixed or deleted, never skipped. Flags <c>Skip = "..."</c> on an xUnit attribute
/// (<c>Fact</c>, <c>Theory</c>, <c>InlineData</c> and the ones that derive from them).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SkippedTestAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.SkippedTest];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.Attribute);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var attribute = (AttributeSyntax)context.Node;
        AttributeArgumentSyntax? skip = attribute.ArgumentList?.Arguments
            .FirstOrDefault(argument => argument.NameEquals?.Name.Identifier.ValueText == "Skip");

        if (skip is not null && IsFromXunit(context.SemanticModel.GetTypeInfo(attribute, context.CancellationToken).Type))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.SkippedTest, skip.GetLocation()));
        }
    }

    private static bool IsFromXunit(ITypeSymbol? type)
    {
        for (; type is not null; type = type.BaseType)
        {
            if (type.ContainingNamespace.ToDisplayString().StartsWith("Xunit", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
