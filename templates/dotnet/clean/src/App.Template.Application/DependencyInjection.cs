using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace App.Template.Application;

public static class DependencyInjection
{
    /// <summary>Finds validators and every <c>*Handler</c>, so adding a use case never touches this file.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        Assembly assembly = typeof(DependencyInjection).Assembly;
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        IEnumerable<Type> handlers = assembly.GetTypes().Where(type =>
            type is { IsClass: true, IsAbstract: false }
            && type.Name.EndsWith("Handler", StringComparison.Ordinal));

        foreach (Type handler in handlers)
        {
            services.AddScoped(handler);
        }

        return services;
    }
}
