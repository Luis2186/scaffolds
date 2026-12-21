using System.Xml.Linq;

namespace App.Template.ArchitectureTests;

/// <summary>
/// A finding is fixed, or relaxed where it appears with its reason beside it. Nothing relaxes the build for a
/// whole project, so these tests read the build files and the .editorconfig of the solution.
/// </summary>
public sealed class BuildSettingsTests
{
    private static readonly string Root = FindSolutionRoot();

    private static readonly string[] BuildFilePatterns = ["*.csproj", "*.props", "*.targets"];

    private static readonly string[] AnalyzerSwitches = ["RunAnalyzers", "RunAnalyzersDuringBuild", "EnableNETAnalyzers"];

    private static readonly string[] IgnoredFolders = ["bin", "obj", ".git", ".claude", "node_modules"];

    /// <summary>The codes that vulnerable packages report. They warn in the build and fail in the Audit workflow.</summary>
    private static readonly string[] AuditCodes = ["NU1900", "NU1901", "NU1902", "NU1903", "NU1904", "NU1905"];

    /// <summary>
    /// Every .editorconfig line that lowers a rule to none, silent or suggestion, with its reason. A new line is
    /// refused: fix the finding, or relax it where it appears with <c>#pragma warning disable</c> and a reason.
    /// </summary>
    private static readonly Dictionary<string, string> LoweredRules = new()
    {
        ["csharp_style_prefer_top_level_statements"] = "Program.cs uses top-level statements, and the style is not enforced elsewhere",
        ["csharp_prefer_simple_using_statement"] = "A using block is as clear as a using declaration",
        ["csharp_prefer_primary_constructors"] = "An explicit constructor is clearer when it has logic",
        ["csharp_style_expression_bodied_methods"] = "A block body is allowed for a method that does more than return",
        ["csharp_style_expression_bodied_constructors"] = "A constructor has a block body",
        ["csharp_style_expression_bodied_properties"] = "A block body is allowed for a property that does more than return",
        ["csharp_style_var_when_type_is_apparent"] = "An explicit type is allowed when it is also clear",
        ["dotnet_diagnostic.CA1062.severity"] = "Nullable reference types already check the arguments",
        ["dotnet_diagnostic.CA1303.severity"] = "The API has no localization",
        ["dotnet_diagnostic.CA2007.severity"] = "ConfigureAwait is irrelevant in ASP.NET Core",
        ["dotnet_diagnostic.CA1848.severity"] = "LoggerMessage source generation is opt-in, case by case",
        ["dotnet_diagnostic.S1135.severity"] = "TODOs are tracked in issues and do not break the build",
        ["dotnet_diagnostic.S2629.severity"] = "Message templates in the logger are intentional",
        ["dotnet_diagnostic.CA1040.severity"] = "Empty marker interfaces are part of the design",
        ["dotnet_diagnostic.CA1716.severity"] = "A type named Error is part of the Result contract",
        ["dotnet_diagnostic.CA1815.severity"] = "Structural equality of Result is not meaningful",
        ["dotnet_diagnostic.CA1000.severity"] = "Static factory members on Result<T>",
        ["dotnet_diagnostic.CA2225.severity"] = "Implicit operators are the intended Result ergonomics",
        ["dotnet_diagnostic.CA1030.severity"] = "RaiseEvent is a domain method, not a CLR event",
        ["dotnet_diagnostic.CA1724.severity"] = "Type and namespace overlap (Result)",
        ["dotnet_diagnostic.CA1812.severity"] = "Handlers and endpoints are created by dependency injection or reflection",
        ["dotnet_diagnostic.CA1515.severity"] = "Shared types are public in some projects",
        ["dotnet_diagnostic.CA1859.severity"] = "Returning the concrete type is a micro-optimization",
        ["dotnet_diagnostic.CA1873.severity"] = "Evaluating logging arguments is acceptable in behaviors",
        ["dotnet_diagnostic.CA1308.severity"] = "ToLowerInvariant is intentional to normalize slugs",
        ["dotnet_diagnostic.CA1056.severity"] = "Storage URLs are opaque strings, not navigable URIs",
        ["dotnet_diagnostic.CA1054.severity"] = "Storage URLs are opaque strings, not navigable URIs",
        ["dotnet_diagnostic.CA1711.severity"] = "The Handler suffix is the integration messaging contract",
        ["dotnet_diagnostic.CA1031.severity"] = "Catching Exception is intentional where processing must not stop",
        ["dotnet_diagnostic.S1121.severity"] = "Null-coalescing assignment in an expression is the lazy-initialization idiom",
        ["dotnet_diagnostic.IDE0005.severity"] = "It reports fully qualified names as unused usings",
        ["dotnet_diagnostic.IDE0011.severity"] = "Braces are a preference, not a rule",
        ["dotnet_diagnostic.IDE0010.severity"] = "A default case already covers the missing ones",
        ["dotnet_diagnostic.IDE0032.severity"] = "An explicit field is clearer when the getter has logic",
        ["dotnet_diagnostic.IDE0023.severity"] = "A block body is allowed for operators",
        ["dotnet_diagnostic.IDE0040.severity"] = "Accessibility on interface members is optional",
        ["dotnet_diagnostic.IDE0046.severity"] = "Collapsing to a conditional is a preference",
        ["dotnet_diagnostic.IDE0058.severity"] = "Fluent dependency injection chains discard their value",
        ["dotnet_diagnostic.IDE0072.severity"] = "A switch does not need an arm for every case",
        ["dotnet_diagnostic.IDE0305.severity"] = "Collection initialization simplification is a preference",
        ["dotnet_diagnostic.IDE0290.severity"] = "An explicit constructor is clearer when it has logic",
        ["dotnet_diagnostic.IDE0340.severity"] = "An unbound generic in nameof and typeof is a preference",
        ["[tests/**.cs] dotnet_diagnostic.CS1591.severity"] = "Tests need no XML documentation",
        ["[tests/**.cs] dotnet_diagnostic.CA1707.severity"] = "Test names have underscores",
        ["[tests/**.cs] dotnet_diagnostic.IDE0290.severity"] = "Plain constructors in small test fixtures",
        ["[tests/**.cs] dotnet_diagnostic.CA1305.severity"] = "Culture does not matter in a test",
        ["[tests/**.cs] dotnet_diagnostic.S6580.severity"] = "Culture does not matter in a test",
        ["[tests/**.cs] dotnet_diagnostic.CA1307.severity"] = "NetArchTest asks for no StringComparison",
        ["[**/Migrations/*.cs] dotnet_analyzer_diagnostic.severity"] = "Migrations are generated by EF Core",
    };

    [Fact]
    public void NoWarn_IsOnlyCs1591InTheSolutionProps()
    {
        string[] violations =
        [
            .. BuildFiles()
                .SelectMany(file => Values(file, "NoWarn").Select(code => (File: Relative(file), Code: code)))
                .Where(setting => setting is not { File: "Directory.Build.props", Code: "CS1591" })
                .Select(setting => $"{setting.File} has NoWarn {setting.Code}"),
        ];

        violations.Should().BeEmpty("XML documentation is the only warning that is hidden, because it hides no finding");
    }

    [Fact]
    public void WarningsAreErrors_AndNothingWeakensTheAnalysis()
    {
        string[] violations =
        [
            .. BuildFiles().SelectMany(file => Weakenings(file).Select(setting => $"{Relative(file)}: {setting}")),
        ];

        violations.Should().BeEmpty();
    }

    [Fact]
    public void TheEditorconfig_DoesNotLowerARuleWithoutReason()
    {
        string[] lowered = [.. EditorconfigFiles().SelectMany(LoweredLines)];

        lowered.Except(LoweredRules.Keys).Should().BeEmpty("a rule is relaxed only where it appears, with its reason beside it");
    }

    [Fact]
    public void TheLoweredRulesThatAreAllowed_AreStillInTheEditorconfig()
    {
        string[] lowered = [.. EditorconfigFiles().SelectMany(LoweredLines)];

        LoweredRules.Keys.Except(lowered).Should().BeEmpty("remove an allowed rule when its line is gone");
    }

    private static IEnumerable<string> Weakenings(string file)
    {
        foreach (string code in Values(file, "WarningsNotAsErrors").Where(c => !AuditCodes.Contains(c)))
        {
            yield return $"WarningsNotAsErrors has {code}";
        }

        foreach (string value in Values(file, "TreatWarningsAsErrors").Where(v => v != "true"))
        {
            yield return $"TreatWarningsAsErrors is {value}";
        }

        foreach (string name in AnalyzerSwitches)
        {
            foreach (string value in Values(file, name).Where(v => v == "false"))
            {
                yield return $"{name} is {value}";
            }
        }

        foreach (string value in Values(file, "AnalysisMode").Where(v => v != "All"))
        {
            yield return $"AnalysisMode is {value}";
        }
    }

    /// <summary>The settings that name a rule and lower it, written as "key" or "[section] key".</summary>
    private static IEnumerable<string> LoweredLines(string file)
    {
        string section = string.Empty;

        foreach (string raw in File.ReadLines(file))
        {
            string line = raw.Trim();

            if (line.StartsWith('['))
            {
                section = line;
                continue;
            }

            string[] parts = line.Split('=', 2);
            string value = parts.Length < 2 ? string.Empty : parts[1].Split('#')[0].Trim();
            string severity = value.Split(':')[^1].Trim();

            if (severity is "none" or "silent" or "suggestion" && !line.StartsWith('#'))
            {
                string key = parts[0].Trim();
                yield return section is "[*.cs]" or "" ? key : $"{section} {key}";
            }
        }
    }

    private static string[] Values(string file, string element) =>
    [
        .. XDocument.Load(file)
            .Descendants()
            .Where(e => e.Name.LocalName == element)
            .SelectMany(e => e.Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(value => !value.StartsWith("$(", StringComparison.Ordinal)),
    ];

    private static IEnumerable<string> BuildFiles() => BuildFilePatterns.SelectMany(Files);

    private static IEnumerable<string> EditorconfigFiles() => Files(".editorconfig");

    private static IEnumerable<string> Files(string pattern) =>
        Directory.EnumerateFiles(Root, pattern, SearchOption.AllDirectories)
            .Where(file => !Relative(file).Split('/').Any(part => IgnoredFolders.Contains(part)));

    private static string Relative(string file) => Path.GetRelativePath(Root, file).Replace('\\', '/');

    private static string FindSolutionRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (folder.EnumerateFiles("*.slnx").Any())
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("The solution file was not found above " + AppContext.BaseDirectory);
    }
}
