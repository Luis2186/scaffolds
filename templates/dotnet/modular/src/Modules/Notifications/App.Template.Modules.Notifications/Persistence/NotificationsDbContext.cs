using App.Template.Modules.Notifications.Domain;
using App.Template.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;

namespace App.Template.Modules.Notifications.Persistence;

internal sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options)
    : ModuleDbContext(options, SchemaName)
{
    public const string SchemaName = "notifications";

    public DbSet<Notification> Notifications => Set<Notification>();
}
