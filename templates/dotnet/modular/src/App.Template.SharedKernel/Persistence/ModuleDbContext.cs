using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace App.Template.SharedKernel.Persistence;

/// <summary>Keeps a module inside its own database schema.</summary>
public abstract class ModuleDbContext(DbContextOptions options, string schema) : DbContext(options)
{
    public string Schema { get; } = schema;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        Assembly module = GetType().Assembly;
        modelBuilder.ApplyConfigurationsFromAssembly(module);
    }
}
