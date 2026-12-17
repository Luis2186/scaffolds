using App.Template.Api.Hosting;
#if (sample)
using App.Template.Modules.Notifications;
using App.Template.Modules.Orders;
#endif
using App.Template.SharedKernel.Modules;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddApiDefaults();
#if (sample)
builder.Services.AddModules(builder.Configuration, new OrdersModule(), new NotificationsModule());
#else
builder.Services.AddModules(builder.Configuration);
#endif

WebApplication app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateModulesAsync();
}

app.UseApiDefaults();

await app.RunAsync();
