using System.Reflection;
using System.Text.RegularExpressions;
using App.Template.SharedKernel.Messaging;
using App.Template.SharedKernel.Modules;
using App.Template.SharedKernel.Persistence;
using HttpNamespace;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

namespace App.Template.ArchitectureTests;

/// <summary>Every module that the API references is found and checked. New modules need no changes here.</summary>
public sealed class ModuleTests
{
    private const string Prefix = "App.Template.Modules.";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex EventName = new(
        "^[a-z0-9]+(-[a-z0-9]+)*\\.[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant, RegexTimeout);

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

    [Fact]
    public void EachModule_HasOneModuleClass_NamedAfterIt()
    {
        string[] misplaced =
        [
            .. Modules.Select(module => (Module: module, Expected: NameOf(module) + "Module"))
                .Where(item => item.Module.GetExportedTypes().Count(type => type.IsAssignableTo(typeof(IModule)) && type.Name == item.Expected) != 1)
                .Select(item => $"{item.Module.GetName().Name} needs a public {item.Expected}"),
        ];

        misplaced.Should().BeEmpty("a module is a public <Name>Module : IModule");
    }

    [Fact]
    public void ModuleDbContexts_KeepTheModuleInItsOwnSchema() =>
        Modules.SelectMany(module => module.GetTypes())
            .Where(type => type.IsAssignableTo(typeof(DbContext)) && !type.IsAssignableTo(typeof(ModuleDbContext)))
            .Select(type => type.FullName)
            .Should().BeEmpty("a module DbContext inherits ModuleDbContext or OutboxDbContext, which set its schema");

    [Fact]
    public void Handlers_AndEndpoints_AreInTheFolderOfTheirFeature_AndNamedAfterIt()
    {
        Type[] pieces = [.. Modules.SelectMany(module => module.GetTypes()).Where(IsFeaturePiece)];

        string[] misplaced = [.. pieces.Where(type => !IsInFeatureFolder(type)).Select(type => type.FullName!)];

        misplaced.Should().BeEmpty("a feature is Features/<Feature>/<Feature>Handler.cs and <Feature>Endpoint.cs");
    }

    [Fact]
    public void Contracts_KnowNoModuleExceptOtherContracts() =>
        ContractAssemblies().SelectMany(contracts => ModuleReferences(contracts)
                .Where(name => !name.EndsWith(".Contracts", StringComparison.Ordinal))
                .Select(name => $"{contracts.GetName().Name} uses {name}"))
            .Should().BeEmpty("Contracts is the part that other modules see, so it never leans on the module");

    [Fact]
    public void IntegrationEvents_AreNamedModuleDotWhatHappened()
    {
        string[] misplaced =
        [
            .. ContractAssemblies()
                .SelectMany(contracts => contracts.GetExportedTypes()
                    .Where(type => !type.IsInterface && type.IsAssignableTo(typeof(IIntegrationEvent)))
                    .Select(type => (Module: NameOf(contracts).ToLowerInvariant(), Name: IntegrationEventName.Of(type), Type: type)))
                .Where(item => !EventName.IsMatch(item.Name) || !item.Name.StartsWith(item.Module + ".", StringComparison.Ordinal))
                .Select(item => $"{item.Type.FullName} is named {item.Name}"),
        ];

        misplaced.Should().BeEmpty("the name is <module>.<what-happened>, in lowercase and with hyphens");
    }

    [Fact]
    public void SharedKernel_KnowsNoModule() =>
        ModuleReferences(typeof(IModule).Assembly).Should().BeEmpty("the shared kernel has no business rules");

    [Fact]
    public void Api_HasNoFeatures() =>
        typeof(Program).Assembly.GetTypes()
            .Where(type => type.Namespace?.Contains(".Features", StringComparison.Ordinal) == true)
            .Select(type => type.FullName)
            .Should().BeEmpty("the Api connects the modules and every feature lives in one of them");

    private static bool IsFeaturePiece(Type type) =>
        type.Name.EndsWith("Handler", StringComparison.Ordinal)
        || (type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IApiEndpoint)));

    private static bool IsInFeatureFolder(Type type)
    {
        string[] folders = type.Namespace?.Split('.') ?? [];
        string kind = type.Name.EndsWith("Handler", StringComparison.Ordinal) ? "Handler" : "Endpoint";
        return folders.Contains("Features") && type.Name == folders[^1] + kind;
    }

    private static IEnumerable<Assembly> ContractAssemblies() =>
        Modules.SelectMany(ModuleReferences)
            .Where(name => name.EndsWith(".Contracts", StringComparison.Ordinal))
            .Distinct()
            .Select(Assembly.Load);

    /// <summary>"Billing" for App.Modules.Billing and for App.Modules.Billing.Contracts.</summary>
    private static string NameOf(Assembly assembly) =>
        assembly.GetName().Name![Prefix.Length..].Replace(".Contracts", string.Empty, StringComparison.Ordinal);

    private static IEnumerable<string> ModuleReferences(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal));
}
