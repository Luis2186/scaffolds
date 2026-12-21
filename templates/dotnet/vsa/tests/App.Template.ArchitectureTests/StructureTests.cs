using System.Reflection;
using App.Template.Api.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using HttpNamespace;
using Microsoft.EntityFrameworkCore;

namespace App.Template.ArchitectureTests;

/// <summary>A feature is one folder, with its pieces named after it. AGENTS.md says where each kind of class lives.</summary>
public sealed class StructureTests
{
    private const string Features = "App.Template.Api.Features";
    private static readonly Assembly Api = typeof(AppDbContext).Assembly;

    [Fact]
    public void Handlers_AreInTheFolderOfTheirFeature_AndNamedAfterIt()
    {
        Type[] handlers = [.. Api.GetTypes().Where(type => type.Name.EndsWith("Handler", StringComparison.Ordinal) && !type.IsAssignableTo(typeof(IExceptionHandler)))];

        string[] misplaced = [.. handlers.Where(type => !IsPiece(type, "Handler")).Select(type => type.FullName!)];

        misplaced.Should().BeEmpty("a handler is Features/<Entities>/<Feature>/<Feature>Handler.cs");
    }

    [Fact]
    public void Endpoints_AreInTheFolderOfTheirFeature_AndNamedAfterIt()
    {
        Type[] endpoints = [.. Api.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IApiEndpoint)))];

        string[] misplaced = [.. endpoints.Where(type => !IsPiece(type, "Endpoint")).Select(type => type.FullName!)];

        misplaced.Should().BeEmpty("an endpoint is Features/<Entities>/<Feature>/<Feature>Endpoint.cs");
    }

    [Fact]
    public void Validators_AreInAFeature()
    {
        string[] misplaced =
        [
            .. Api.GetTypes()
                .Where(type => type.IsAssignableTo(typeof(IValidator))
                    && type.Namespace?.StartsWith(Features + ".", StringComparison.Ordinal) != true)
                .Select(type => type.FullName!),
        ];

        misplaced.Should().BeEmpty("the validator of the input is part of the feature");
    }

    [Fact]
    public void ThereAreNoRepositories()
    {
        string[] repositories = [.. Api.GetTypes().Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal)).Select(type => type.FullName!)];

        repositories.Should().BeEmpty("the handler uses the DbContext directly");
    }

    [Fact]
    public void TheDbContext_AndTheMappings_AreInPersistence()
    {
        string[] misplaced =
        [
            .. Api.GetTypes()
                .Where(type => type.IsAssignableTo(typeof(DbContext))
                    || type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEntityTypeConfiguration<>)))
                .Where(type => type.Namespace?.StartsWith("App.Template.Api.Persistence", StringComparison.Ordinal) != true)
                .Select(type => type.FullName!),
        ];

        misplaced.Should().BeEmpty();
    }

    [Fact]
    public void TheEntitiesOfTheDbContext_AreInDomain()
    {
        string[] misplaced =
        [
            .. typeof(AppDbContext).GetProperties()
                .Where(property => property.PropertyType.IsGenericType
                    && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
                .Select(property => property.PropertyType.GenericTypeArguments[0])
                .Where(entity => entity.Namespace?.StartsWith("App.Template.Api.Domain", StringComparison.Ordinal) != true)
                .Select(entity => entity.FullName!),
        ];

        misplaced.Should().BeEmpty();
    }

    /// <summary>A piece of a feature is in Features.&lt;Entities&gt;.&lt;Feature&gt; and its name is the feature plus its kind.</summary>
    private static bool IsPiece(Type type, string kind)
    {
        string[] folders = type.Namespace?.Split('.') ?? [];
        return type.Namespace?.StartsWith(Features + ".", StringComparison.Ordinal) == true
            && folders.Length == Features.Split('.').Length + 2
            && type.Name == folders[^1] + kind;
    }
}
