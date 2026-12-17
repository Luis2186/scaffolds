using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace App.Template.SharedKernel.Modules;

/// <summary>The only public type of a module. The API knows nothing else about it.</summary>
public interface IModule
{
    void Register(IServiceCollection services, IConfiguration configuration);

    Task MigrateAsync(IServiceProvider services);
}
