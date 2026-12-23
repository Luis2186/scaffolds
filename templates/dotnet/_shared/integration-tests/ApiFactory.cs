using App.Template.IntegrationTests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(ApiFactory))]

namespace App.Template.IntegrationTests;

/// <summary>
/// One API and one PostgreSQL container for the whole assembly.
/// Tests run in parallel, so each one creates its own data and never assumes an empty database.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Durability is off because the database is thrown away.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off")
        .Build();

    /// <summary>Every log event the API writes.</summary>
    public CapturedLogs Logs { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        // Starts the API here, once. The test classes run in parallel, and each one would start its own the first time it
        // asks for a client: several would migrate the empty database at the same time, and sometimes one would fail.
        _ = Server;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development applies the migrations on startup.
        builder.UseEnvironment("Development");
        string connectionString = _postgres.GetConnectionString();
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(Logs));
    }
}
