using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace App.Template.Analyzers;

/// <summary>
/// CONV003: the code of an <c>Error</c> is <c>&lt;Entities&gt;.&lt;Reason&gt;</c>. Checks the constant passed
/// as <c>code</c> to the constructor of <c>Error</c> or of a type that derives from it. An empty code (the
/// error that means "no error") and codes that are not constants are not checked.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ErrorCodeAnalyzer : DiagnosticAnalyzer
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex CodeFormat = new(
        @"^[A-Z][A-Za-z0-9]*\.[A-Z][A-Za-z0-9]*$", RegexOptions.CultureInvariant, RegexTimeout);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.ErrorCodeFormat];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Analyze,
            SyntaxKind.ObjectCreationExpression,
            SyntaxKind.ImplicitObjectCreationExpression,
            SyntaxKind.PrimaryConstructorBaseType);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        ArgumentListSyntax? arguments = context.Node switch
        {
            BaseObjectCreationExpressionSyntax creation => creation.ArgumentList,
            PrimaryConstructorBaseTypeSyntax baseType => baseType.ArgumentList,
            _ => null,
        };

        if (arguments is null || context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol is not IMethodSymbol constructor
            || !IsError(constructor.ContainingType))
        {
            return;
        }

        foreach (ArgumentSyntax argument in arguments.Arguments)
        {
            Optional<object?> value = context.SemanticModel.GetConstantValue(argument.Expression, context.CancellationToken);

            if (value.Value is string { Length: > 0 } code && IsCodeArgument(constructor, argument, arguments)
                && !CodeFormat.IsMatch(code))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rules.ErrorCodeFormat, argument.GetLocation(), code));
            }
        }
    }

    private static bool IsError(INamedTypeSymbol? type)
    {
        for (; type is not null; type = type.BaseType)
        {
            if (type.Name == "Error")
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCodeArgument(IMethodSymbol constructor, ArgumentSyntax argument, ArgumentListSyntax arguments)
    {
        if (argument.NameColon is { } name)
        {
            return string.Equals(name.Name.Identifier.ValueText, "code", StringComparison.OrdinalIgnoreCase);
        }

        int position = arguments.Arguments.IndexOf(argument);
        return position < constructor.Parameters.Length
            && string.Equals(constructor.Parameters[position].Name, "code", StringComparison.OrdinalIgnoreCase);
    }
}
