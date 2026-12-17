using System.Reflection;
using App.Template.SharedKernel.Messaging;
using App.Template.SharedKernel.Modules;
using Microsoft.EntityFrameworkCore.Migrations;

namespace App.Template.ArchitectureTests;

/// <summary>Every module that the API references is found and checked. New modules need no changes here.</summary>
public sealed class ModuleTests
{
    private const string Prefix = "App.Template.Modules.";

    private static readonly Assembly[] Modules = [.. ModuleReferences(typeof(Program).Assembly).Select(Assembly.Load)];
#if (sample)

    [Fact]
    public void Modules_AreFound() => Modules.Should().HaveCount(2);
#endif

    [Fact]
    public void Modules_KnowOtherModulesOnlyByTheirContracts() =>
        Modules.SelectMany(module => ModuleReferences(module)
                .Where(name => !name.EndsWith(".Contracts", StringComparison.Ordinal))
                .Select(name => $"{module.GetName().Name} uses {name}"))
            .Should().BeEmpty();

    [Fact]
    public void Modules_ExposeOnlyTheirModuleClass() =>
        Modules.SelectMany(module => module.GetExportedTypes())
            .Where(type => !type.IsAssignableTo(typeof(IModule)) && !type.IsAssignableTo(typeof(Migration)))
            .Should().BeEmpty();

    [Fact]
    public void IntegrationEvents_HaveAUniqueName() =>
        Modules.SelectMany(ModuleReferences)
            .Where(name => name.EndsWith(".Contracts", StringComparison.Ordinal))
            .Distinct()
            .SelectMany(name => Assembly.Load(name).GetExportedTypes())
            .Where(type => !type.IsInterface && type.IsAssignableTo(typeof(IIntegrationEvent)))
            .Select(IntegrationEventName.Of)
            .Should().OnlyHaveUniqueItems();

    private static IEnumerable<string> ModuleReferences(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal));
}
