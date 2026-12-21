using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace App.Template.Analyzers;

/// <summary>
/// CONV004 and CONV005: a rule is relaxed only where it is needed, with the reason beside it.
/// <c>#pragma warning disable</c> needs a comment on the same line, and <c>[SuppressMessage]</c> needs a
/// <c>Justification</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SuppressionReasonAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [Rules.PragmaWithoutReason, Rules.SuppressMessageWithoutReason];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(AnalyzePragmas);
        context.RegisterSyntaxNodeAction(AnalyzeAttribute, SyntaxKind.Attribute);
    }

    private static void AnalyzePragmas(SyntaxTreeAnalysisContext context)
    {
        SyntaxNode root = context.Tree.GetRoot(context.CancellationToken);

        foreach (SyntaxNode node in root.DescendantNodes(descendIntoTrivia: true))
        {
            if (node is PragmaWarningDirectiveTriviaSyntax pragma
                && pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword)
                && !HasReason(pragma))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rules.PragmaWithoutReason, pragma.GetLocation()));
            }
        }
    }

    private static bool HasReason(PragmaWarningDirectiveTriviaSyntax pragma) =>
        pragma.DescendantTrivia().Any(trivia =>
            trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && trivia.ToString().TrimStart('/').Trim().Length > 0);

    private static void AnalyzeAttribute(SyntaxNodeAnalysisContext context)
    {
        var attribute = (AttributeSyntax)context.Node;

        if (context.SemanticModel.GetTypeInfo(attribute, context.CancellationToken).Type is not { Name: "SuppressMessageAttribute" or "UnconditionalSuppressMessageAttribute" } type
            || type.ContainingNamespace.ToDisplayString() != "System.Diagnostics.CodeAnalysis")
        {
            return;
        }

        AttributeArgumentSyntax? justification = attribute.ArgumentList?.Arguments
            .FirstOrDefault(argument => argument.NameEquals?.Name.Identifier.ValueText == "Justification");
        Optional<object?> reason = justification is null
            ? default
            : context.SemanticModel.GetConstantValue(justification.Expression, context.CancellationToken);

        if (reason.Value is not string text || string.IsNullOrWhiteSpace(text))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Rules.SuppressMessageWithoutReason, attribute.GetLocation(), type.Name.Replace("Attribute", string.Empty)));
        }
    }
}
