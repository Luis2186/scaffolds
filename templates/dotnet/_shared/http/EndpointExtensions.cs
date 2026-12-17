using System.Reflection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HttpNamespace;

public static class EndpointExtensions
{
    public static IServiceCollection AddApiEndpoints(this IServiceCollection services, Assembly assembly)
    {
        IEnumerable<ServiceDescriptor> endpoints = assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IApiEndpoint)))
            .Select(type => ServiceDescriptor.Singleton(typeof(IApiEndpoint), type));

        services.TryAddEnumerable(endpoints);
        return services;
    }

    public static void MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        foreach (IApiEndpoint endpoint in app.ServiceProvider.GetServices<IApiEndpoint>())
        {
            endpoint.MapEndpoint(app);
        }
    }
}
