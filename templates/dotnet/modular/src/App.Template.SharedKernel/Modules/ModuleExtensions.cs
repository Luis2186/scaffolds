using System.Reflection;
using App.Template.SharedKernel.Http;
using App.Template.SharedKernel.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace App.Template.SharedKernel.Modules;

public static class ModuleExtensions
{
    public static IServiceCollection AddModules(
        this IServiceCollection services, IConfiguration configuration, params IModule[] modules)
    {
        foreach (IModule module in modules)
        {
            module.Register(services, configuration);
            services.AddSingleton(module);
        }

        return services;
    }

    /// <summary>Development and tests only. Production runs migrations as a deployment step.</summary>
    public static async Task MigrateModulesAsync(this IServiceProvider services)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        foreach (IModule module in services.GetServices<IModule>())
        {
            await module.MigrateAsync(scope.ServiceProvider);
        }
    }

    /// <summary>Registers the endpoints, validators and every <c>*Handler</c> of a module.</summary>
    public static IServiceCollection AddFeatures(this IServiceCollection services, Assembly assembly)
    {
        services.AddApiEndpoints(assembly);
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        IEnumerable<Type> handlers = assembly.GetTypes().Where(type =>
            type is { IsClass: true, IsAbstract: false }
            && type.Name.EndsWith("Handler", StringComparison.Ordinal));

        foreach (Type handler in handlers)
        {
            services.TryAddScoped(handler);
        }

        return services;
    }

    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services, IConfiguration configuration, string schema)
        where TContext : ModuleDbContext
    {
        string connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' is missing.");

        services.AddDbContext<TContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", schema))
            .UseSnakeCaseNamingConvention());
        services.AddHealthChecks().AddDbContextCheck<TContext>(schema);
        return services;
    }
}
