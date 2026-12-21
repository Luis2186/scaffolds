using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace App.Template.Analyzers;

/// <summary>
/// CONV002: only <c>ResultExtensions</c> turns an <c>Error</c> into HTTP. A call to
/// <c>Results.Problem</c>, <c>Results.ValidationProblem</c> or the same methods of <c>TypedResults</c> is an
/// error anywhere else. Exception handlers that write through <c>IProblemDetailsService</c> are not affected.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProblemResponseAnalyzer : DiagnosticAnalyzer
{
    private const string AllowedType = "ResultExtensions";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.ProblemOutsideResultExtensions];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.Invocation);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        IMethodSymbol method = ((IInvocationOperation)context.Operation).TargetMethod;

        if (BuildsProblem(method) && !IsInside(context.ContainingSymbol, AllowedType))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Rules.ProblemOutsideResultExtensions,
                context.Operation.Syntax.GetLocation(),
                $"{method.ContainingType.Name}.{method.Name}"));
        }
    }

    private static bool BuildsProblem(IMethodSymbol method) =>
        method.Name is "Problem" or "ValidationProblem"
        && method.ContainingType.Name is "Results" or "TypedResults"
        && method.ContainingType.ContainingNamespace.ToDisplayString() == "Microsoft.AspNetCore.Http";

    private static bool IsInside(ISymbol symbol, string typeName)
    {
        for (INamedTypeSymbol? type = symbol.ContainingType; type is not null; type = type.ContainingType)
        {
            if (type.Name == typeName)
            {
                return true;
            }
        }

        return false;
    }
}
