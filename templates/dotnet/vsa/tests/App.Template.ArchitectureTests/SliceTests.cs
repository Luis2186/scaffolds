using System.Reflection;
using App.Template.Api.Persistence;
using NetArchTest.Rules;
using TestResult = NetArchTest.Rules.TestResult;

namespace App.Template.ArchitectureTests;

/// <summary>A slice can change or be deleted without looking at the others.</summary>
public sealed class SliceTests
{
    private const string Features = "App.Template.Api.Features";
    private static readonly Assembly Api = typeof(AppDbContext).Assembly;

    [Fact]
    public void Slices_DoNotUseEachOther()
    {
        // A slice is a namespace like Features.<Entity>.<Feature>.
        string[] slices = [.. Api.GetTypes()
            .Select(t => t.Namespace)
            .OfType<string>()
            .Where(n => n.StartsWith(Features + ".", StringComparison.Ordinal))
            .Distinct()];

        IEnumerable<string> violations = slices.SelectMany(slice =>
        {
            string[] others = [.. slices.Where(s => s != slice)];
            TestResult result = Types.InAssembly(Api)
                .That().ResideInNamespace(slice)
                .ShouldNot().HaveDependencyOnAny(others)
                .GetResult();
            return result.FailingTypeNames ?? [];
        });

        violations.Should().BeEmpty();
    }

    [Fact]
    public void Domain_DoesNotKnowFeaturesPersistenceNorHttp()
    {
        TestResult result = Types.InAssembly(Api)
            .That().ResideInNamespace("App.Template.Api.Domain")
            .ShouldNot().HaveDependencyOnAny(
                Features,
                "App.Template.Api.Persistence",
                "App.Template.Api.Http",
                "Microsoft.AspNetCore",
                "Microsoft.EntityFrameworkCore")
            .GetResult();

        result.FailingTypeNames.Should().BeNullOrEmpty();
    }
}
