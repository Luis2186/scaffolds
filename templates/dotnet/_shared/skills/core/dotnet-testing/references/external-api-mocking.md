# External API Mocking (WireMock)

Testing integrations with external HTTP APIs using WireMock.NET running as a Testcontainers Docker container.

## When to Use

Use WireMock when your SUT calls an external HTTP API (via HttpClient, Refit, etc.) and you need to:

- Verify the correct request schema is sent.
- Control the response (status code, body) to test different code paths.
- Keep integration tests hermetic (no live external service required).

This is NOT an E2E test — you're testing that YOUR service handles the HTTP interaction correctly, not that the external service works.

## Packages

```xml
<PackageReference Include="Testcontainers" Version="3.9.0" />
<PackageReference Include="Testcontainers.PostgreSql" Version="3.9.0" />
<PackageReference Include="WireMock.Net.Testcontainers" Version="1.6.0" />
```

## WebApplicationFactory Setup

```csharp
public class CustomWebApplicationFactory : WebApplicationFactory<IApiMarker>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder()
        .WithImage("postgres:latest")
        .WithDatabase("test")
        .WithUsername("admin")
        .WithPassword("admin")
        .Build();

    // WireMock as a Docker container via Testcontainers
    private readonly IContainer _wireMockContainer = new ContainerBuilder()
        .WithImage("wiremock/wiremock:3.7.0")
        .WithPortBinding(8080, true)
        .WithBindMount(GetAbsolutePath("mocks"), "/home/wiremock")   // mount mock definitions
        .Build();

    private string _wireMockUrl = string.Empty;

    public HttpClient HttpClient { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _dbContainer.StartAsync();
        await _wireMockContainer.StartAsync();

        _wireMockUrl = $"http://127.0.0.1:{_wireMockContainer.GetMappedPublicPort(8080)}";

        HttpClient = CreateClient();
    }

    public new async Task DisposeAsync()
    {
        await _dbContainer.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Override config via environment variables — cleaner than services.Remove/Add
        Environment.SetEnvironmentVariable("ConnectionStrings:Postgres", _dbContainer.GetConnectionString());
        Environment.SetEnvironmentVariable("CarrierApi:BaseUrl", _wireMockUrl);
        Environment.SetEnvironmentVariable("StockApi:BaseUrl", _wireMockUrl);
    }

    private static string GetAbsolutePath(string relativePath)
    {
        var currentExecutablePath = AppDomain.CurrentDomain.BaseDirectory;
        var resultUri = new Uri(new Uri(currentExecutablePath), relativePath);
        return Path.GetFullPath(resultUri.AbsolutePath);
    }
}
```

One WireMock instance can mock multiple external services — differentiate by URL path.

## Mock Definition Files

Place JSON stubs under `tests/YourProject.Tests/mocks/mappings/`. Set **Copy to Output Directory** to "Copy if Newer" for all files in the `mocks/` folder.

### Stub format

```json
{
  "request": {
    "method": "POST",
    "url": "/api/shipments",
    "bodyPatterns": [
      { "matchesJsonPath": "$[?(@.orderId)]" },
      { "matchesJsonPath": "$[?(@.address)]" }
    ]
  },
  "response": {
    "status": 200,
    "bodyFileName": "CarrierShipmentResponse.json",
    "headers": { "Content-Type": "application/json" }
  }
}
```

Response body files go under `mocks/__files/`. Use `jsonBody` inline for simple payloads:

```json
{
  "response": {
    "status": 200,
    "jsonBody": { "IsSuccess": true, "ErrorMessage": "" },
    "headers": { "Content-Type": "application/json" }
  }
}
```

### Multiple stubs for conditional responses

Use `matchesJsonPath` expressions to branch on request content:

```json
// stock-check-valid.json — quantity 1-5: in stock
{ "bodyPatterns": [{ "matchesJsonPath": "$.products[?(@.quantity > 0 && @.quantity <= 5)]" }] }

// stock-check-no-products.json — quantity > 5: out of stock
{ "bodyPatterns": [{ "matchesJsonPath": "$.products[?(@.quantity > 5)]" }] }

// stock-check-invalid.json — quantity == 0: 400
{ "bodyPatterns": [{ "matchesJsonPath": "$.products[?(@.quantity == 0)]" }] }
```

See [WireMock request matching docs](https://wiremock.org/docs/request-matching/) for the full matcher API.

## Writing the Integration Test

```csharp
[Fact]
public async Task CreateShipment_ShouldSucceed_WhenRequestIsValid()
{
    // Arrange
    var request = new CreateShipmentRequest("12345", address, "Modern Shipping", "test@example.com", items);

    // Act
    var httpResponse = await factory.HttpClient.PostAsJsonAsync("/api/shipments", request);
    var result = (await httpResponse.Content.ReadFromJsonAsync<ShipmentResponse>(_jsonOptions))!;

    // Assert
    httpResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    result.OrderId.Should().Be("12345");
}

[Fact]
public async Task CreateShipment_ShouldFail_WhenProductsOutOfStock()
{
    // Arrange — quantity > 5 triggers the "out of stock" stub
    var items = new List<ShipmentItem> { new("Samsung Electronics", 10) };
    var request = new CreateShipmentRequest("12345", address, "Modern Shipping", "test@example.com", items);

    // Act
    var httpResponse = await factory.HttpClient.PostAsJsonAsync("/api/shipments", request);
    var problem = await httpResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();

    // Assert
    httpResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    problem?.Errors.Should().ContainKey("ProductsNotAvailableInStock");
}
```

## Key Rules

- One WireMock container per test run (shared via `ICollectionFixture`).
- Inject the mock URL into the SUT via environment variables / `ConfigureWebHost` — not by replacing services in DI.
- Stubs are stateless JSON files committed to the repo. Tests themselves do not configure WireMock at runtime.
- Always test error/validation paths, not just the happy path.
- On Linux/CI, use relative path for the bind mount. On Windows local dev, `GetAbsolutePath` converts the relative path.
