using App.Template.Api.Hosting;
using App.Template.Api.Http;
using App.Template.Business;
using App.Template.Data;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddApiDefaults();
builder.Services.AddBusiness(builder.Configuration);
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();
builder.Services.AddApiEndpoints(typeof(Program).Assembly);

WebApplication app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateDatabaseAsync();
}

app.UseApiDefaults();

await app.RunAsync();
