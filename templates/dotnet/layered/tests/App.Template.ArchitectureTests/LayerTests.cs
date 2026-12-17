using System.Reflection;
using App.Template.Data;

namespace App.Template.ArchitectureTests;

/// <summary>Dependencies go down only: Api, Business, Data.</summary>
public sealed class LayerTests
{
    private static readonly Assembly BusinessLayer = typeof(Business.DependencyInjection).Assembly;
    private static readonly Assembly DataLayer = typeof(AppDbContext).Assembly;

    [Fact]
    public void Data_DoesNotKnowTheLayersAbove() =>
        References(DataLayer).Should().NotContain(["App.Template.Business", "App.Template.Api"]);

    [Fact]
    public void Business_DoesNotKnowHttp() =>
        References(BusinessLayer).Should().NotContain(r =>
            r == "App.Template.Api" || r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));

    private static IEnumerable<string> References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!);
}
