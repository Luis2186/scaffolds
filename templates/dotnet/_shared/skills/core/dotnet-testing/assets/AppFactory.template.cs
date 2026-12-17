// Template: WebApplicationFactory for functional tests.
// Drop into: tests/{MyApp}.FunctionalTests/Fixtures/AppFactory.cs
//
// Wires the test version of the Host pointing at the shared database container
// and replacing JWT bearer with TestAuthHandler so tests can control claims per request.

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MyApp.Modules.{Module}.IntegrationTests.Fixtures;

namespace MyApp.FunctionalTests.Fixtures;

public sealed class AppFactory : WebApplicationFactory<Program>
{
    private readonly DbContainerFixture _db;

    public AppFactory(DbContainerFixture db) => _db = db;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _db.ConnectionString,
                ["Authentication:Authority"] = "https://test-issuer.invalid",
                ["Authentication:Audience"] = "app-test",
                ["Cors:AllowedOrigins:0"] = "https://test.invalid"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // Replace the JWT bearer scheme with the TestAuthHandler.
            services.RemoveAll(typeof(IAuthenticationSchemeProvider));

            services
                .AddAuthentication(defaultScheme: TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.SchemeName,
                    _ => { });
        });
    }
}

public static class AppFactoryExtensions
{
    public static AppFactory WithUser(
        this AppFactory factory,
        Guid? userId = null,
        string email = "test@app.internal",
        params string[] roles)
    {
        var user = new TestUser(userId ?? Guid.NewGuid(), email, roles);

        var configured = (AppFactory)factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IStartupFilter>(new InsertTestUserStartupFilter(user));
            });
        });

        return configured;
    }

    public static AppFactory WithoutUser(this AppFactory factory) =>
        (AppFactory)factory.WithWebHostBuilder(_ => { });
}

public sealed record TestUser(Guid UserId, string Email, IReadOnlyList<string> Roles);

internal sealed class InsertTestUserStartupFilter(TestUser user) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            app.Use(async (ctx, nextMiddleware) =>
            {
                ctx.Items[TestAuthHandler.TestUserKey] = user;
                await nextMiddleware();
            });
            next(app);
        };
}
