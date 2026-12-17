using System.Reflection;
using FluentValidation;

namespace App.Template.Api.Features;

internal static class DependencyInjection
{
    /// <summary>Finds validators and every <c>*Handler</c>, so adding a slice never touches this file.</summary>
    public static IServiceCollection AddFeatures(this IServiceCollection services)
    {
        Assembly assembly = typeof(DependencyInjection).Assembly;
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        IEnumerable<Type> handlers = assembly.GetTypes().Where(type =>
            type is { IsClass: true, IsAbstract: false }
            && type.Name.EndsWith("Handler", StringComparison.Ordinal)
            && type.Namespace?.StartsWith(typeof(DependencyInjection).Namespace!, StringComparison.Ordinal) == true);

        foreach (Type handler in handlers)
        {
            services.AddScoped(handler);
        }

        return services;
    }
}
