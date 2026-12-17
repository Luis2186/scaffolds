using App.Template.Api.Features;
using App.Template.Api.Hosting;
using App.Template.Api.Http;
using App.Template.Api.Persistence;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddApiDefaults();
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddFeatures();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();
builder.Services.AddApiEndpoints(typeof(Program).Assembly);

WebApplication app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateDatabaseAsync();
}

app.UseApiDefaults();

await app.RunAsync();
