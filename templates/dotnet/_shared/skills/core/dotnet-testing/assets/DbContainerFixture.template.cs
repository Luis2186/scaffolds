// Template: shared database container fixture for integration tests.
// Drop into: tests/Modules/{Module}/{MyApp}.Modules.{Module}.IntegrationTests/Fixtures/DbContainerFixture.cs
//
// One container per test RUN, shared across the IntegrationTestCollection.
// Migrations applied once at fixture init.
// Per-test reset via Respawn.
//
// This template uses PostgreSQL as the example provider. For Oracle, SQL Server, MySQL,
// etc., swap the Testcontainers package, builder, container type, EF UseX, and the
// Respawn DbAdapter. The structure stays identical. A short Oracle example block is at
// the bottom of this file for reference when porting to Oracle.

using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Respawn;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyApp.Modules.{Module}.IntegrationTests.Fixtures;

public sealed class DbContainerFixture : IAsyncLifetime
{
    private const string Username = "test";
    private const string Password = "TestOnlyPassword_DoNotShare_42";
    private const string DatabaseName = "app_test";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithUsername(Username)
        .WithPassword(Password)
        .WithDatabase(DatabaseName)
        .WithReuse(IsLocalDevEnvironment())
        .WithLabel("app.test.kind", "db")
        .Build();

    private Respawner _respawner = null!;

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        ConnectionString = _container.GetConnectionString();

        await ApplyMigrationsAsync();

        _respawner = await Respawner.CreateAsync(
            ConnectionString,
            new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                SchemasToInclude = ["public"],
                TablesToIgnore = [new Table("public", "__EFMigrationsHistory")]
            });
    }

    public Task ResetDatabaseAsync() => _respawner.ResetAsync(ConnectionString);

    public async Task DisposeAsync() => await _container.DisposeAsync();

    // --- Implementation details ---------------------------------------------

    private async Task ApplyMigrationsAsync()
    {
        // If your project ships a dedicated Migrations runner project, invoke it here
        // (see the commented Oracle block at the bottom for a process-based example).
        // Otherwise, apply migrations directly via a fresh DbContext:

        var options = new DbContextOptionsBuilder<{Module}DbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using var context = new {Module}DbContext(options);
        await context.Database.MigrateAsync();
    }

    private static bool IsLocalDevEnvironment() =>
        Environment.GetEnvironmentVariable("CI") != "true";
}

[CollectionDefinition(IntegrationTestCollection.Name, DisableParallelization = true)]
public sealed class IntegrationTestCollection : ICollectionFixture<DbContainerFixture>
{
    public const string Name = "Integration";
}

[Collection(IntegrationTestCollection.Name)]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected DbContainerFixture Fixture { get; }

    protected IntegrationTestBase(DbContainerFixture fixture) => Fixture = fixture;

    public Task InitializeAsync() => Fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected {Module}DbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<{Module}DbContext>()
            .UseNpgsql(Fixture.ConnectionString)
            .Options;

        return new {Module}DbContext(options);
    }
}

// ============================================================================
// Reference: Oracle variant
// ============================================================================
//
// For Oracle, the structure stays the same. Replace:
//
//   using Testcontainers.PostgreSql;        →  using Testcontainers.Oracle;
//   using Oracle.EntityFrameworkCore.Infrastructure;
//   using Oracle.ManagedDataAccess.Client;
//
//   PostgreSqlContainer / PostgreSqlBuilder →  OracleContainer / OracleBuilder
//   .WithImage("postgres:16-alpine")        →  .WithImage("container-registry.oracle.com/database/express:21.3.0-xe")
//   _container.GetConnectionString()        →  custom builder using OracleConnectionStringBuilder
//                                              (DataSource = $"//{host}:{port}/XEPDB1")
//
//   DbAdapter.Postgres                      →  DbAdapter.Oracle
//   SchemasToInclude = ["public"]           →  SchemasToInclude = ["NEXUS"] (or your schema)
//
//   UseNpgsql(...)                          →  UseOracle(..., oracle =>
//                                                  oracle.UseOracleSQLCompatibility(
//                                                      OracleSQLCompatibility.DatabaseVersion19))
//
// If your Oracle setup uses split-schema (owner role with DDL grants + app role with DML),
// the fixture should also CREATE USER and GRANT statements during init via a SYS/SYSTEM
// connection. See project-specific overrides for the exact roles, passwords, and grants.
//
// If the project has a dedicated migrations runner (a console project that applies
// migrations as the schema owner in production), prefer invoking it via Process:
//
//   var processInfo = new ProcessStartInfo
//   {
//       FileName = "dotnet",
//       Arguments = $"""run --project "{migrationsProjectPath}" --no-build""",
//       UseShellExecute = false,
//       RedirectStandardOutput = true,
//       RedirectStandardError = true
//   };
//   processInfo.Environment["ConnectionStrings__Default"] = OwnerConnectionString;
//
//   using var process = Process.Start(processInfo)!;
//   await process.WaitForExitAsync();
//   if (process.ExitCode != 0) { /* throw with stderr */ }
