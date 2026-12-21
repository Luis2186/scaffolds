using App.Template.Analyzers;
using Microsoft.CodeAnalysis;

namespace App.Template.AnalyzerTests;

public sealed class NestedCallAnalyzerTests
{
    [Theory]
    [InlineData("Sample.Average(Sample.Sum(2, 2));")]
    [InlineData("Sample.Log(Stopwatch.GetElapsedTime(0).TotalMilliseconds);")]
    [InlineData("Sample.Process(await Sample.FetchAsync());")]
    [InlineData("Sample.Process((await Sample.FetchAsync()).Trim());")]
    [InlineData("Sample.Average((Sample.Sum(1, 2)));")]
    [InlineData("Sample.Average((int)Sample.Sum(1, 2));")]
    [InlineData("Sample.Show(Sample.FetchAsync()?.ToString());")]
    [InlineData("Sample.Open(new Uri(Sample.FetchAsync().ToString()));")]
    [InlineData("Sample.Show(Sample.Sum(1, 2).ToString());")]
    [InlineData("Sample.Show(Sample.Name()!);")]
    [InlineData("Sample.Show(Sample.Name() as string);")]
    [InlineData("Sample.Show((string?)Sample.Name());")]
    [InlineData("Sample.Open(new Uri(Sample.Name()!));")]
    public async Task ACall_AsAnArgument_IsAnError(string statement)
    {
        string code = AnalyzerRunner.InMethod(statement);
        string[] ids = await AnalyzerRunner.Ids<NestedCallAnalyzer>(code);

        ids.Should().Equal("CONV001");
    }

    [Fact]
    public async Task EachNestedCall_IsReported()
    {
        string code = AnalyzerRunner.InMethod("Sample.Average(Sample.Sum(Sample.Sum(1, 2), 3));");
        string[] ids = await AnalyzerRunner.Ids<NestedCallAnalyzer>(code);

        ids.Should().Equal("CONV001", "CONV001");
    }

    [Theory]
    [InlineData("int sum = Sample.Sum(2, 2); Sample.Average(sum);")]
    [InlineData("string text = Sample.Sum(1, 2).ToString().Trim();")]
    [InlineData("Sample.Apply(x => Sample.Sum(x, 1));")]
    [InlineData("Sample.Wrap(new Box { Value = Sample.Sum(1, 2) });")]
    [InlineData("Sample.Total(new[] { Sample.Sum(1, 2) });")]
    [InlineData("Sample.Total([Sample.Sum(1, 2)]);")]
    [InlineData("Sample.Show(nameof(Sample));")]
    [InlineData("Sample.Show(typeof(Sample).Name);")]
    [InlineData("Sample.Show(default);")]
    [InlineData("Sample.Open(new Uri(\"https://example.com\"));")]
    [InlineData("Sample.Average(1 + Sample.Sum(1, 2));")]
    [InlineData("Sample.Average(Sample.Items.Length > 1 ? Sample.Sum(1, 2) : Sample.Sum(2, 3));")]
    [InlineData("Sample.Show($\"{Sample.Sum(1, 2)}\");")]
    [InlineData("Sample.Total([..Sample.Items.Select(x => x)]);")]
    public async Task AVariable_AChain_OrACallInsideALambdaOrInitializer_IsAllowed(string statement)
    {
        string code = AnalyzerRunner.InMethod(statement);
        string[] ids = await AnalyzerRunner.Ids<NestedCallAnalyzer>(code);

        ids.Should().BeEmpty();
    }

    [Fact]
    public async Task TheDiagnostic_IsAnErrorThatAnEditorconfigCannotLower()
    {
        string code = AnalyzerRunner.InMethod("Sample.Average(Sample.Sum(2, 2));");
        Diagnostic[] diagnostics = await AnalyzerRunner.Diagnose<NestedCallAnalyzer>(code);

        Diagnostic diagnostic = diagnostics.Should().ContainSingle().Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.Descriptor.CustomTags.Should().Contain(WellKnownDiagnosticTags.NotConfigurable);
    }
}
