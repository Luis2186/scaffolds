using System.Reflection;
using App.Template.Data;
using FluentValidation;
using HttpNamespace;
using Microsoft.EntityFrameworkCore;

namespace App.Template.ArchitectureTests;

/// <summary>Each kind of class lives in the layer and the folder that AGENTS.md gives it, with the name it describes.</summary>
public sealed class StructureTests
{
    private static readonly Assembly ApiLayer = typeof(Program).Assembly;
    private static readonly Assembly BusinessLayer = typeof(Business.DependencyInjection).Assembly;
    private static readonly Assembly DataLayer = typeof(AppDbContext).Assembly;

    [Fact]
    public void Endpoints_AreInApiEndpoints_AndNamedEndpoints()
    {
        Type[] endpoints = Implementing(ApiLayer, typeof(IApiEndpoint));

        string[] misplaced = Misplaced(endpoints, "App.Template.Api.Endpoints", "Endpoints");

        misplaced.Should().BeEmpty();
    }

    [Fact]
    public void Repositories_AreInDataRepositories_AndNamedRepository()
    {
        Type[] repositories = [.. DataLayer.GetTypes().Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal))];

        string[] misplaced = Misplaced(repositories, "App.Template.Data.Repositories", "Repository");

        misplaced.Should().BeEmpty();
    }

    [Fact]
    public void EntityConfigurations_AreInDataConfigurations_AndNamedConfiguration()
    {
        Type[] configurations = ImplementingGeneric(DataLayer, typeof(IEntityTypeConfiguration<>));

        string[] misplaced = Misplaced(configurations, "App.Template.Data.Configurations", "Configuration");

        misplaced.Should().BeEmpty();
    }

    [Fact]
    public void TheEntitiesOfTheDbContext_AreInDataEntities()
    {
        Type[] entities =
        [
            .. typeof(AppDbContext).GetProperties()
                .Where(property => property.PropertyType.IsGenericType
                    && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
                .Select(property => property.PropertyType.GenericTypeArguments[0]),
        ];

        string[] misplaced = Misplaced(entities, "App.Template.Data.Entities", string.Empty);

        misplaced.Should().BeEmpty();
    }

    [Fact]
    public void ServicesAndValidators_AreInBusiness()
    {
        Type[] dataTypes = DataLayer.GetTypes();
        Type[] outside = [.. ApiLayer.GetTypes().Concat(dataTypes)];

        string[] inTheWrongLayer =
        [
            .. outside
                .Where(type => type.Name.EndsWith("Service", StringComparison.Ordinal) || type.IsAssignableTo(typeof(IValidator)))
                .Select(type => type.FullName!),
        ];

        inTheWrongLayer.Should().BeEmpty("rules and validators belong to Business: Api only routes and Data only stores");
    }

    [Fact]
    public void Services_AreInAFolderOfAnEntity()
    {
        string[] atTheRoot =
        [
            .. BusinessLayer.GetTypes()
                .Where(type => type.Name.EndsWith("Service", StringComparison.Ordinal)
                    && type.Namespace == "App.Template.Business")
                .Select(type => type.FullName!),
        ];

        atTheRoot.Should().BeEmpty("a service is Business/<Entities>/<Entity>Service.cs");
    }

    private static Type[] Implementing(Assembly assembly, Type contract) =>
        [.. assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(contract))];

    private static Type[] ImplementingGeneric(Assembly assembly, Type contract) =>
        [.. assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false }
            && type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == contract))];

    /// <summary>The types that are outside the folder (a namespace and the ones under it) or do not end with the suffix.</summary>
    private static string[] Misplaced(IEnumerable<Type> types, string folder, string suffix) =>
    [
        .. types
            .Where(type => !IsIn(type, folder) || !type.Name.EndsWith(suffix, StringComparison.Ordinal))
            .Select(type => type.FullName!),
    ];

    private static bool IsIn(Type type, string folder) =>
        type.Namespace == folder || type.Namespace?.StartsWith(folder + ".", StringComparison.Ordinal) == true;
}
