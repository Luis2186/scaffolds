using App.Template.Modules.Notifications.Features.NotifyOrderCancelled;
using App.Template.Modules.Notifications.Persistence;
using App.Template.Modules.Orders.Contracts;
using App.Template.SharedKernel.Messaging;
using App.Template.SharedKernel.Modules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace App.Template.Modules.Notifications;

public sealed class NotificationsModule : IModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<NotificationsDbContext>(configuration, NotificationsDbContext.SchemaName);
        services.AddFeatures(typeof(NotificationsModule).Assembly);
        services.AddIntegrationEventHandler<OrderCancelledIntegrationEvent, NotifyOrderCancelledHandler>();
    }

    public Task MigrateAsync(IServiceProvider services) =>
        services.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync();
}
