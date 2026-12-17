using System.Reflection;
using App.Template.Domain.Results;

namespace App.Template.ArchitectureTests;

/// <summary>Dependencies point inward: Infrastructure and Api know Application, Application knows Domain.</summary>
public sealed class DependencyTests
{
    private static readonly Assembly DomainLayer = typeof(Result).Assembly;
    private static readonly Assembly ApplicationLayer = typeof(Application.DependencyInjection).Assembly;

    [Fact]
    public void Domain_DependsOnlyOnTheRuntime() =>
        References(DomainLayer).Should().OnlyContain(r => r.StartsWith("System", StringComparison.Ordinal));

    [Fact]
    public void Application_DoesNotKnowInfrastructureNorHttp() =>
        References(ApplicationLayer).Should().NotContain(r =>
            r == "App.Template.Infrastructure"
            || r == "App.Template.Api"
            || r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
            || r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));

    private static IEnumerable<string> References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!);
}
