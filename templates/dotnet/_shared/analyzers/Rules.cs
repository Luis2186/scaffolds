using Microsoft.CodeAnalysis;

namespace App.Template.Analyzers;

/// <summary>
/// The rules of docs/conventions.md that the compiler can check. They are always errors, and
/// <see cref="WellKnownDiagnosticTags.NotConfigurable"/> keeps an .editorconfig from lowering them.
/// </summary>
internal static class Rules
{
    public static readonly DiagnosticDescriptor NestedCall = Create(
        "CONV001",
        "A call is an argument of another call",
        "The call '{0}' is an argument of another call: assign its result to a variable and pass the variable");

    public static readonly DiagnosticDescriptor ProblemOutsideResultExtensions = Create(
        "CONV002",
        "Problem responses are built only in ResultExtensions",
        "'{0}' builds a problem response: only ResultExtensions turns an Error into HTTP");

    public static readonly DiagnosticDescriptor ErrorCodeFormat = Create(
        "CONV003",
        "An error code is <Entities>.<Reason>",
        "The error code '{0}' must be <Entities>.<Reason>, for example 'Invoices.NotFound'");

    public static readonly DiagnosticDescriptor PragmaWithoutReason = Create(
        "CONV004",
        "A disabled warning needs its reason beside it",
        "'#pragma warning disable' needs a comment with the reason on the same line");

    public static readonly DiagnosticDescriptor SuppressMessageWithoutReason = Create(
        "CONV005",
        "A suppressed message needs a justification",
        "'{0}' needs a Justification with the reason");

    public static readonly DiagnosticDescriptor SkippedTest = Create(
        "CONV006",
        "A test is not skipped",
        "This test is skipped with 'Skip': fix it or delete it");

    public static readonly DiagnosticDescriptor[] All =
    [
        NestedCall,
        ProblemOutsideResultExtensions,
        ErrorCodeFormat,
        PragmaWithoutReason,
        SuppressMessageWithoutReason,
        SkippedTest,
    ];

    private static DiagnosticDescriptor Create(string id, string title, string message) =>
        new(
            id,
            title,
            message,
            "Conventions",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.NotConfigurable);
}
