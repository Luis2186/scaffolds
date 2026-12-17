# Functional Tests

End-to-end tests that exercise the full HTTP pipeline: routing, model binding, validation, the Mediator pipeline, EF, the real database, and Problem Details responses. Slow; reserve for the contract-level guarantees the API publishes.

## Setup at a glance

- `AppFactory : WebApplicationFactory<Program>` wires the test version of the Host.
- The same `DbContainerFixture` is reused (DO NOT spin a separate container).
- The DbContext registration is swapped to point at the container.
- A `TestAuthHandler` replaces the JWT bearer scheme so tests control `ClaimsPrincipal` per request.

## Program class accessibility

With top-level statements (default since .NET 6), the compiler-generated `Program` class is
`internal`. `WebApplicationFactory<Program>` from a test assembly will fail to compile
unless the app project exposes it. Add this to the **bottom** of the app's `Program.cs`:

```csharp
// Required for WebApplicationFactory<Program> in the test assembly
public partial class Program { }
```

Alternatively, use a public marker interface and `WebApplicationFactory<IApiMarker>`:

```csharp
// In the API project
public interface IApiMarker { }

// In the test
public sealed class AppFactory : WebApplicationFactory<IApiMarker> { ... }
```

## The AppFactory

Full template in `assets/AppFactory.template.cs`. The skeleton:

```csharp
public sealed class AppFactory(DbContainerFixture fixture)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = fixture.ConnectionString,
                ["Authentication:Authority"] = "https://test-issuer.invalid",
                ["Authentication:Audience"] = "app-test"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // Swap auth — test handler in place of JWT bearer.
            services.RemoveAll(typeof(IAuthenticationSchemeProvider));
            services
                .AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.SchemeName, _ => { });
        });
    }
}
```

`UseEnvironment("Testing")` lets the Host detect the test environment and adjust as needed (disable rate limiting, simplify logging, etc.).

## Test class

```csharp
// File: tests/FunctionalTests/Sales/Orders/CreateOrderEndpointTests.cs
namespace MyApp.FunctionalTests.Sales.Orders;

[Collection(IntegrationTestCollection.Name)]
public sealed class CreateOrderEndpointTests
    : IntegrationTestBase, IClassFixture<AppFactory>
{
    private readonly AppFactory _factory;

    public CreateOrderEndpointTests(DbContainerFixture fixture, AppFactory factory)
        : base(fixture)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Should_Return201WithLocation_When_ValidPayload()
    {
        // Arrange
        var customer = CustomerBuilder.AnExistingCustomer().Build();
        await SeedAsync(customer);

        var client = _factory.WithUser(roles: ["SalesAgent"]).CreateClient();

        var request = new
        {
            customerId = customer.Id.Value,
            reference = "ORD-001",
            notes = "Test order"
        };

        // Act
        var response = await client.PostAsJsonAsync("api/v1/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        var body = await response.Content.ReadFromJsonAsync<CreatedResource>();
        body.Should().NotBeNull();
        body!.Id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Should_Return400WithProblemDetails_When_ReferenceIsEmpty()
    {
        // Arrange
        var customer = CustomerBuilder.AnExistingCustomer().Build();
        await SeedAsync(customer);

        var client = _factory.WithUser(roles: ["SalesAgent"]).CreateClient();

        var request = new { customerId = customer.Id.Value, reference = "", notes = (string?)null };

        // Act
        var response = await client.PostAsJsonAsync("api/v1/orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem.Should().NotBeNull();
        problem!.Status.Should().Be(400);
        problem.Type.Should().Be("https://tools.ietf.org/html/rfc9110#section-15.5.1");
        problem.Extensions.Should().ContainKey("traceId");
        problem.Extensions.Should().ContainKey("code");
    }

    [Fact]
    public async Task Should_Return401_When_NoAuthHeader()
    {
        var client = _factory.WithoutUser().CreateClient();
        var request = new { customerId = Guid.NewGuid(), reference = "x", notes = (string?)null };

        var response = await client.PostAsJsonAsync("api/v1/orders", request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private async Task SeedAsync(Customer customer)
    {
        await using var db = CreateDbContext();
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
    }
}
```

Observations:
- The class implements BOTH `IClassFixture<AppFactory>` (one factory per class) AND inherits `IntegrationTestBase` (the shared DB container across the whole collection).
- `_factory.WithUser(roles: [...])` is a fluent extension that returns a configured factory whose `TestAuthHandler` will inject those roles.
- Assertions check the Problem Details shape rigorously — `traceId`, `code`, RFC `Type` link. The API contract is part of what the test guards.

## TestAuthHandler

Template in `assets/TestAuthHandler.template.cs`. The job: read a `TestUser` from `HttpContext.Items` (set by the per-request configuration) and produce a `ClaimsPrincipal`.

```csharp
public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.Items.TryGetValue(TestUserKey, out var raw) && raw is TestUser user)
        {
            var identity = new ClaimsIdentity(SchemeName);
            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()));
            identity.AddClaim(new Claim(ClaimTypes.Email, user.Email));
            foreach (var role in user.Roles)
                identity.AddClaim(new Claim(ClaimTypes.Role, role));

            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

        return Task.FromResult(AuthenticateResult.NoResult());
    }

    internal const string TestUserKey = "__test_user__";
}
```

The factory extension wires the per-request claims by inserting a small middleware:

```csharp
public static AppFactory WithUser(
    this AppFactory factory,
    Guid? userId = null,
    string email = "test@app.internal",
    params string[] roles)
{
    var user = new TestUser(userId ?? Guid.NewGuid(), email, roles);

    return (AppFactory)factory.WithWebHostBuilder(builder =>
    {
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter>(new InsertTestUserStartupFilter(user));
        });
    });
}
```

`InsertTestUserStartupFilter` adds a middleware that copies the singleton `TestUser` into `HttpContext.Items` BEFORE auth runs.

## Seeding via the DbContext, not via HTTP

Tests that require existing data seed it directly through the DbContext. Seeding through endpoints multiplies what is being tested (auth flow + create flow + the actual test).

```csharp
// Good — direct seed
await using var db = CreateDbContext();
db.Customers.Add(customer);
await db.SaveChangesAsync();

// Bad — recursive HTTP setup
await client.PostAsJsonAsync("api/v1/customers", new { name = "..." });
```

The exception: tests whose subject is "the create endpoint correctly produces the side effects that downstream endpoints expect" — those run two endpoints on purpose.

## Asserting on the API contract

Functional tests are the LAST place where breaking changes get caught. Assert with rigor:

```csharp
// Status code
response.StatusCode.Should().Be(HttpStatusCode.Created);

// Headers
response.Headers.Location.Should().NotBeNull();
response.Headers.GetValues("api-supported-versions").Should().Contain("1.0");

// Body shape (typed)
var body = await response.Content.ReadFromJsonAsync<CreatedResource>();
body.Should().NotBeNull();
body!.Id.Should().NotBeEmpty();

// Body shape (Problem Details)
var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
problem!.Status.Should().Be(400);
problem.Title.Should().Be("Bad Request");
problem.Extensions.Should().ContainKey("traceId");
problem.Extensions["errors"].Should().NotBeNull();
```

`ReadFromJsonAsync<T>` uses `System.Text.Json` with default options. If the API uses custom converters, configure them on the test side too:

```csharp
private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
};
```

## What functional tests cover

- Routing (correct URL → correct action).
- Model binding (`[FromBody]`, `[FromRoute]`, `[FromQuery]`).
- Validation pipeline + Problem Details output.
- API versioning (`api-supported-versions`, `api-deprecated-versions`).
- Authentication (401 without claims, 403 with wrong policy).
- OpenAPI generation (smoke test that `/openapi/v1.json` returns a valid document).
- Idempotency keys (when introduced).

## What functional tests do NOT cover

- Detailed business invariants — those are unit tests.
- DB-specific behavior (provider constraints, raw SQL) — integration tests.
- Performance — separate load tests.
- The internal interaction between modules (integration events) — dedicated integration test collection.

## Performance budget

Each functional test pays the cost of:
- Bootstrap of `Program.cs` (~200ms warm, several seconds cold).
- Mediator pipeline + EF query/save (~50-300ms).
- HTTP round-trip (~5-10ms local).

Target: under 500ms per test after warm-up. If your functional tests exceed 1 second on average, investigate fixture lifecycle — most often the factory is being rebuilt per test instead of per class.
