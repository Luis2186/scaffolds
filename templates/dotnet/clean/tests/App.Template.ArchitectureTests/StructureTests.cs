using System.Reflection;
using App.Template.Domain.Results;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using HttpNamespace;
using Microsoft.EntityFrameworkCore;

namespace App.Template.ArchitectureTests;

/// <summary>Each kind of class lives in the project and the folder that AGENTS.md gives it, with the name it describes.</summary>
public sealed class StructureTests
{
    private static readonly Assembly DomainLayer = typeof(Result).Assembly;
    private static readonly Assembly ApplicationLayer = typeof(Application.DependencyInjection).Assembly;
    private static readonly Assembly InfrastructureLayer = typeof(Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly ApiLayer = typeof(Program).Assembly;

    private static readonly Assembly[] Layers = [DomainLayer, ApplicationLayer, InfrastructureLayer, ApiLayer];

    [Fact]
    public void Infrastructure_DoesNotKnowApi()
    {
        string[] references = [.. InfrastructureLayer.GetReferencedAssemblies().Select(a => a.Name!)];

        references.Should().NotContain("App.Template.Api", "dependencies point inward");
    }

    [Fact]
    public void RepositoryInterfaces_AreInDomain_AndTheirImplementationsInInfrastructure()
    {
        string[] misplaced =
        [
            .. Layers.SelectMany(layer => layer.GetTypes().Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal))
                .Where(type => layer != (type.IsInterface ? DomainLayer : InfrastructureLayer))
                .Select(type => type.FullName!)),
        ];

        misplaced.Should().BeEmpty("Domain defines I<Entity>Repository and Infrastructure implements it");
    }

    [Fact]
    public void Handlers_AreInApplication_InAFolderOfTheirUseCase()
    {
        Type[] handlers = [.. Layers.SelectMany(layer => layer.GetTypes()).Where(type => type.Name.EndsWith("Handler", StringComparison.Ordinal) && !type.IsAssignableTo(typeof(IExceptionHandler)))];

        string[] misplaced =
        [
            .. handlers
                .Where(type => type.Assembly != ApplicationLayer || type.Name != LastFolder(type) + "Handler")
                .Select(type => type.FullName!),
        ];

        misplaced.Should().BeEmpty("a handler is Application/<Entities>/<UseCase>/<UseCase>Handler.cs");
    }

    [Fact]
    public void Endpoints_AreInApiEndpoints_AndNamedEndpoint()
    {
        Type[] endpoints = [.. ApiLayer.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IApiEndpoint)))];

        string[] misplaced =
        [
            .. endpoints
                .Where(type => type.Namespace?.StartsWith("App.Template.Api.Endpoints.", StringComparison.Ordinal) != true
                    || !type.Name.EndsWith("Endpoint", StringComparison.Ordinal))
                .Select(type => type.FullName!),
        ];

        misplaced.Should().BeEmpty("an endpoint is Api/Endpoints/<Entities>/<UseCase>Endpoint.cs");
    }

    [Fact]
    public void Validators_AreInApplication()
    {
        string[] misplaced =
        [
            .. Layers.Where(layer => layer != ApplicationLayer)
                .SelectMany(layer => layer.GetTypes())
                .Where(type => type.IsAssignableTo(typeof(IValidator)))
                .Select(type => type.FullName!),
        ];

        misplaced.Should().BeEmpty("the validator is part of the use case");
    }

    [Fact]
    public void TheDbContext_IsInInfrastructure()
    {
        string[] misplaced =
        [
            .. Layers.Where(layer => layer != InfrastructureLayer)
                .SelectMany(layer => layer.GetTypes())
                .Where(type => type.IsAssignableTo(typeof(DbContext)) || IsMapping(type))
                .Select(type => type.FullName!),
        ];

        misplaced.Should().BeEmpty("Infrastructure holds the DbContext and the mappings");
    }

    private static bool IsMapping(Type type) =>
        type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEntityTypeConfiguration<>));

    private static string LastFolder(Type type) => type.Namespace![(type.Namespace!.LastIndexOf('.') + 1)..];
}
