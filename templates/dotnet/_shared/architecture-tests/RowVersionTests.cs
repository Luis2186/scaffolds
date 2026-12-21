using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace App.Template.ArchitectureTests;

/// <summary>An entity that can be edited has a row version, so two simultaneous changes give a 409 and not a lost update.</summary>
public sealed class RowVersionTests
{
    [Fact]
    public void EveryEntityThatCanBeEdited_HasAConcurrencyToken()
    {
        string[] withoutToken =
        [
            .. DbContextTypes().SelectMany(EditableEntities)
                .Where(entity => !RowVersionExclusions.NotEdited.ContainsKey(entity.ClrType.Name))
                .Where(entity => !entity.GetProperties().Any(property => property.IsConcurrencyToken))
                .Select(entity => entity.DisplayName()),
        ];

        withoutToken.Should().BeEmpty("add builder.Property<uint>(\"Version\").IsRowVersion() to its configuration");
    }

    private static IEnumerable<IEntityType> EditableEntities(Type contextType)
    {
        using DbContext context = CreateContext(contextType);

        return
        [
            .. context.Model.GetEntityTypes()
                .Where(entity => !entity.IsOwned() && !entity.HasSharedClrType && entity.BaseType is null)
                .Where(entity => entity.FindPrimaryKey() is not null),
        ];
    }

    /// <summary>Building the model needs no database: the connection is only opened by a query.</summary>
    private static DbContext CreateContext(Type contextType)
    {
        Type builderType = typeof(DbContextOptionsBuilder<>).MakeGenericType(contextType);
        var options = (DbContextOptionsBuilder)Activator.CreateInstance(builderType)!;
        options.UseNpgsql("Host=localhost");
        return (DbContext)Activator.CreateInstance(contextType, options.Options)!;
    }

    private static Type[] DbContextTypes() =>
    [
        .. SolutionAssemblies()
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsAbstract: false, IsClass: true } && type.IsAssignableTo(typeof(DbContext))),
    ];

    /// <summary>The API and every assembly of this solution that it references, directly or not.</summary>
    private static List<Assembly> SolutionAssemblies()
    {
        string solution = typeof(RowVersionTests).Assembly.GetName().Name!.Replace(".ArchitectureTests", ".", StringComparison.Ordinal);
        List<Assembly> found = [typeof(Program).Assembly];

        for (int index = 0; index < found.Count; index++)
        {
            IEnumerable<AssemblyName> references = found[index].GetReferencedAssemblies()
                .Where(name => name.Name!.StartsWith(solution, StringComparison.Ordinal));

            foreach (AssemblyName reference in references)
            {
                Assembly assembly = Assembly.Load(reference);

                if (!found.Contains(assembly))
                {
                    found.Add(assembly);
                }
            }
        }

        return found;
    }
}
