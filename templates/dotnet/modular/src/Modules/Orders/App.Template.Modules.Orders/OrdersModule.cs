using App.Template.Modules.Orders.Persistence;
using App.Template.SharedKernel.Messaging;
using App.Template.SharedKernel.Modules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace App.Template.Modules.Orders;

public sealed class OrdersModule : IModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<OrdersDbContext>(configuration, OrdersDbContext.SchemaName);
        services.AddFeatures(typeof(OrdersModule).Assembly);
        services.AddOutbox<OrdersDbContext>();
    }

    public Task MigrateAsync(IServiceProvider services) =>
        services.GetRequiredService<OrdersDbContext>().Database.MigrateAsync();
}
