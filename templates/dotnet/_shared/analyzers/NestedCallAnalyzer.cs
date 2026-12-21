using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace App.Template.Analyzers;

/// <summary>
/// CONV001: a call cannot be an argument of another call. <c>Average(Sum(2, 2))</c> becomes
/// <c>int sum = Sum(2, 2); Average(sum)</c>.
/// <para>
/// The outer call can be a method call or <c>new X(...)</c>: the arguments of <c>new X(g())</c> are checked like
/// the arguments of a call. The argument is flagged when a call is its value: the call itself, an <c>await</c>
/// of it, a member read from it (<c>g().x</c>), <c>g()!</c>, a cast (<c>(T)g()</c>, <c>g() as T</c>) or a
/// conditional access (<c>g()?.x</c>). C# has no spread in arguments; <c>[..g()]</c> is a collection expression.
/// Not flagged: method chains (the receiver is not an argument), calls inside a lambda, an object, array or
/// collection initializer or a collection expression, <c>new X()</c> itself as an argument, <c>nameof</c>,
/// <c>typeof</c>, <c>default</c>, and calls inside operators, conditionals and interpolated strings
/// (<c>f(a + g())</c>, <c>f(c ? g() : h())</c>, <c>f($"{g()}")</c>).
/// </para>
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NestedCallAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.NestedCall];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Analyze,
            SyntaxKind.InvocationExpression,
            SyntaxKind.ObjectCreationExpression,
            SyntaxKind.ImplicitObjectCreationExpression,
            SyntaxKind.ThisConstructorInitializer,
            SyntaxKind.BaseConstructorInitializer,
            SyntaxKind.PrimaryConstructorBaseType);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        ArgumentListSyntax? arguments = context.Node switch
        {
            InvocationExpressionSyntax invocation => invocation.ArgumentList,
            BaseObjectCreationExpressionSyntax creation => creation.ArgumentList,
            ConstructorInitializerSyntax initializer => initializer.ArgumentList,
            PrimaryConstructorBaseTypeSyntax baseType => baseType.ArgumentList,
            _ => null,
        };

        if (arguments is null)
        {
            return;
        }

        foreach (ArgumentSyntax argument in arguments.Arguments)
        {
            InvocationExpressionSyntax? call = FindCall(argument.Expression);

            if (call is not null && !context.SemanticModel.GetConstantValue(call, context.CancellationToken).HasValue)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(Rules.NestedCall, call.GetLocation(), call.Expression.ToString()));
            }
        }
    }

    /// <summary>Follows what gives the argument its value, and stops at anything that only contains a call.</summary>
    private static InvocationExpressionSyntax? FindCall(ExpressionSyntax? expression)
    {
        while (expression is not null)
        {
            switch (expression)
            {
                case InvocationExpressionSyntax invocation:
                    return invocation;
                case ConditionalAccessExpressionSyntax access:
                    return FindCall(access.WhenNotNull) ?? FindCall(access.Expression);
                case AwaitExpressionSyntax awaited:
                    expression = awaited.Expression;
                    break;
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    break;
                case MemberAccessExpressionSyntax member:
                    expression = member.Expression;
                    break;
                case ElementAccessExpressionSyntax element:
                    expression = element.Expression;
                    break;
                case PostfixUnaryExpressionSyntax postfix:
                    expression = postfix.Operand;
                    break;
                case CastExpressionSyntax cast:
                    expression = cast.Expression;
                    break;
                case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AsExpression):
                    expression = binary.Left;
                    break;
                default:
                    return null;
            }
        }

        return null;
    }
}
