# Integration Tests

Tests that touch a real database via Testcontainers. Slower than unit tests (~3-5 seconds per test after warm-up); reserve them for code that talks to EF or external systems.

## Setup at a glance

- ONE database container shared across the entire test run via `ICollectionFixture<DbContainerFixture>`.
- Migrations applied ONCE during fixture startup (via a dedicated migrations runner project when one exists).
- State reset BETWEEN tests with `Respawner` (truncates tables, keeps schema).
- Parallel execution DISABLED for the integration collection (`DisableParallelization = true`).

## The container fixture

The full template lives in `assets/DbContainerFixture.template.cs`. The key responsibilities, illustrated for **PostgreSQL** (substitute the matching provider for Oracle, SQL Server, etc.):

```csharp
public sealed class DbContainerFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithUsername("test")
        .WithPassword("TestOnlyPassword_DoNotShare_42")
        .WithDatabase("app_test")
        .Build();

    // Respawn v6 for non-SQL-Server adapters (Postgres, Oracle) requires an OPEN DbConnection,
    // not a connection string. Respawn infers the DbAdapter from the DbConnection SUBTYPE
    // (NpgsqlConnection → Postgres, SqlConnection → SQL Server). The connection-string overload
    // internally creates a SqlConnection and will fail at runtime for Postgres — which is why
    // the connection must be opened and passed explicitly.
    private NpgsqlConnection _dbConnection = null!;
    private Respawner _respawner = null!;   // initialized in InitializeAsync

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        ConnectionString = _container.GetConnectionString();

        _dbConnection = new NpgsqlConnection(ConnectionString);
        await _dbConnection.OpenAsync();

        await ApplyMigrationsAsync();

        _respawner = await Respawner.CreateAsync(
            _dbConnection,
            new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                SchemasToInclude = ["public"],
                TablesToIgnore = [new Table("public", "__EFMigrationsHistory")]
            });
    }

    public Task ResetDatabaseAsync() => _respawner.ResetAsync(_dbConnection);

    public async Task DisposeAsync()
    {
        await _dbConnection.DisposeAsync();
        await _container.DisposeAsync();
    }
}

[CollectionDefinition(IntegrationTestCollection.Name, DisableParallelization = true)]
public sealed class IntegrationTestCollection : ICollectionFixture<DbContainerFixture>
{
    public const string Name = "Integration";
}
```

`DisableParallelization = true` is mandatory. Without it, two tests would share the same schema and trample each other.

For Oracle, swap to `OracleContainer` + `OracleBuilder` + `DbAdapter.Oracle` + the project's actual schema name. For SQL Server, `MsSqlContainer` + `DbAdapter.SqlServer`. Provider-specific connection-string and schema details belong in your project's overrides (e.g. `CLAUDE.md`) and the matching EF skill (e.g. `dotnet-oracle` for Oracle, `dotnet-postgres` for PostgreSQL).

## Test base class

Inherit from a small base class that wires the fixture + per-test cleanup:

```csharp
[Collection(IntegrationTestCollection.Name)]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected DbContainerFixture Fixture { get; }

    protected IntegrationTestBase(DbContainerFixture fixture) => Fixture = fixture;

    public Task InitializeAsync() => Fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(Fixture.ConnectionString)   // swap for UseOracle / UseSqlServer per provider
            .Options;

        return new AppDbContext(options);
    }
}
```

`InitializeAsync` runs BEFORE each test, calls `ResetDatabaseAsync` to truncate user tables. The container stays up; only the data resets. Typical reset: 200-500ms.

## Concrete integration test

```csharp
// File: tests/Modules/Sales/MyApp.Modules.Sales.IntegrationTests/Persistence/OrderPersistenceTests.cs
namespace MyApp.Modules.Sales.IntegrationTests.Persistence;

public sealed class OrderPersistenceTests(DbContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Should_PersistOrder_When_AddAndSaveChangesCalled()
    {
        // Arrange
        var customer = CustomerBuilder.AnExistingCustomer().Build();
        var order = OrderBuilder.AnActiveOrder().ForCustomer(customer.Id).Build();

        await using (var db = CreateDbContext())
        {
            db.Customers.Add(customer);
            db.Orders.Add(order);
            await db.SaveChangesAsync();
        }

        // Act
        Order? loaded;
        await using (var db = CreateDbContext())
        {
            loaded = await db.Orders
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == order.Id);
        }

        // Assert
        loaded.Should().NotBeNull();
        loaded!.Reference.Should().Be(order.Reference);
        loaded.CustomerId.Should().Be(customer.Id);
        loaded.CreatedAt.Should().BeCloseTo(order.CreatedAt, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Should_RejectDuplicateReference_When_SameCustomer()
    {
        // Arrange
        var customer = CustomerBuilder.AnExistingCustomer().Build();
        var first = OrderBuilder.AnActiveOrder().ForCustomer(customer.Id).WithReference("ORD-001").Build();
        var second = OrderBuilder.AnActiveOrder().ForCustomer(customer.Id).WithReference("ORD-001").Build();

        await using (var db = CreateDbContext())
        {
            db.Customers.Add(customer);
            db.Orders.Add(first);
            await db.SaveChangesAsync();
        }

        // Act
        Func<Task> act = async () =>
        {
            await using var db = CreateDbContext();
            db.Orders.Add(second);
            await db.SaveChangesAsync();
        };

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
    }
}
```

Observations:
- Two separate `CreateDbContext` calls: one to seed, one to verify. Catches issues with EF's identity map masking persistence problems.
- `AsNoTracking()` on reads.
- `BeCloseTo` for timestamps because EF round-trips them through provider-specific timestamp resolutions.
- For unique-constraint tests, prefer asserting on the exception type. If you need the provider-specific error code (e.g. Oracle `ORA-00001`, Postgres `23505`), document the assumption clearly.

## Migrations applied via a runner (when one exists)

If the project has a dedicated migrations runner (a console project that applies migrations in production), use it from the fixture to guarantee parity:

```csharp
private async Task ApplyMigrationsAsync()
{
    var processInfo = new ProcessStartInfo
    {
        FileName = "dotnet",
        Arguments = $"run --project {MigrationsProjectPath} --no-build",
        EnvironmentVariables = { ["ConnectionStrings__Default"] = ConnectionString },
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };

    using var process = Process.Start(processInfo)!;
    await process.WaitForExitAsync();

    if (process.ExitCode != 0)
    {
        var err = await process.StandardError.ReadToEndAsync();
        throw new InvalidOperationException($"Migrations failed: {err}");
    }
}
```

Why not `context.Database.MigrateAsync()` directly? Because:
- Production uses the runner, not direct EF migrate. Tests should match.
- The runner connects with the production-grade DDL credentials. Direct migrate would assume the test app has DDL privileges, masking permission bugs.

If your project has NO separate runner (the app applies its own migrations at startup), then `context.Database.MigrateAsync()` in the fixture is acceptable — match what production does.

## Container reuse for local dev (optional)

Testcontainers supports container REUSE: if a container with a given label exists from a previous test run, attach to it instead of starting fresh. Saves the cold-start time (a few minutes for Oracle, seconds for Postgres).

```csharp
private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
    .WithImage("postgres:16-alpine")
    .WithReuse(true)
    .WithLabel("app.test.kind", "db")
    .Build();
```

Enable in `~/.testcontainers.properties`:
```properties
testcontainers.reuse.enable=true
```

In CI, REUSE should be OFF (the container is single-use per job). Detect the CI environment and disable reuse there.

## What integration tests cover

- EF entity configurations (column types, constraints, indexes, FK behavior).
- Custom `migrationBuilder.Sql(...)` blocks (triggers, virtual columns, GRANTs).
- Query handlers that read from the DB.
- Repositories (when they exist).
- Transactional behavior (concurrency tokens, unique violations).
- Custom JSON serialization to/from JSON columns.

## What integration tests do NOT cover

- HTTP endpoint behavior — that's functional tests.
- Authentication / authorization wiring — functional tests with TestAuthHandler.
- Cross-module integration via integration events — design for it explicitly (separate `IntegrationEvents` collection).
- Domain entity invariants — those are unit tests, no DB needed.

## Performance budget

| Phase | Typical time |
|---|---|
| Cold start (first run, no cached image) | 30 seconds (Postgres) — 5 minutes (Oracle) |
| Warm start (image cached, reuse enabled) | 5-60 seconds depending on provider |
| Per-test setup (Respawn reset) | 200-500ms |
| Per-test execution | 50-500ms |

If integration tests are slower than expected for your provider, investigate:
- Did you forget `Respawn` and are re-applying migrations?
- Are you NOT reusing the container?
- Is a test loading thousands of rows when ten would do?

## Duplicate Request/Response DTOs in the Test Project

Do NOT reference the production module's contract types (`CreateShipmentRequest`, `ShipmentResponse`, etc.) directly from the test project. Instead, duplicate them inside the test project.

**Why:** if a production rename (e.g. `Number` → `ShipmentNumber`) is a breaking API change, you want tests to catch it. When the test project shares the same type, the compiler fixes the reference and the test passes silently — hiding the breaking change from clients.

```csharp
// In tests/MyApp.Modules.Shipping.IntegrationTests/Contracts/ShipmentResponse.cs
// Intentional duplicate — NOT a reference to the production type
internal sealed record ShipmentResponse(
    string Number,          // keep the original contract name here
    string OrderId,
    // ... other fields
);
```

When a field is renamed in production and the test duplicate still uses the old name, deserialization will return `null` / default for that field and the assertion will fail — exactly the signal you need.

## Prefer Environment Variables Over `services.Remove`/`services.Replace`

When overriding connections to test containers, set environment variables in `ConfigureWebHost` instead of manipulating the DI container:

```csharp
// Preferred — clean, works regardless of how many services use the connection
protected override void ConfigureWebHost(IWebHostBuilder builder)
{
    Environment.SetEnvironmentVariable("ConnectionStrings:Postgres", _dbContainer.GetConnectionString());
    Environment.SetEnvironmentVariable("RabbitMQConfiguration:Host", _rabbitMqContainer.GetConnectionString());
}
```

Avoid the `services.Remove(services.SingleOrDefault(service => typeof(DbContextOptions<X>) == service.ServiceType))` pattern. It is brittle, order-sensitive, and breaks whenever the production DI registration changes. ASP.NET Core configuration sources resolve left-to-right, so environment variables set before the host builds will override `appsettings.json` transparently.
