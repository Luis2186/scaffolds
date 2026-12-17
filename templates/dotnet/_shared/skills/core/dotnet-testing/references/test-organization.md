# Test Organization

How tests are arranged, named, scoped, and parallelized. The discipline at this level is what keeps a 5,000-test suite usable.

## Project structure

```
tests/
├── MyApp.ArchitectureTests/                          # NetArchTest — see vsa-architecture skill
│   └── ArchitectureTests.cs
│
├── MyApp.FunctionalTests/                            # cross-module HTTP tests
│   ├── Sales/
│   │   ├── Orders/
│   │   │   ├── CreateOrderEndpointTests.cs
│   │   │   └── GetOrderEndpointTests.cs
│   │   └── Customers/
│   ├── Fixtures/
│   │   ├── AppFactory.cs
│   │   └── TestAuthHandler.cs
│   └── MyApp.FunctionalTests.csproj
│
└── Modules/
    └── Sales/
        ├── MyApp.Modules.Sales.UnitTests/
        │   ├── Domain/
        │   │   ├── Orders/OrderTests.cs
        │   │   └── Customers/CustomerTests.cs
        │   ├── Application/
        │   │   └── Orders/CreateOrder/CreateOrderCommandHandlerTests.cs
        │   ├── Builders/
        │   │   ├── OrderBuilder.cs
        │   │   └── CustomerBuilder.cs
        │   ├── Mother.cs
        │   └── MyApp.Modules.Sales.UnitTests.csproj
        │
        └── MyApp.Modules.Sales.IntegrationTests/
            ├── Persistence/
            │   ├── OrderPersistenceTests.cs
            │   └── CustomerPersistenceTests.cs
            ├── Application/                            # handler tests that touch DB
            │   └── Orders/CreateOrderHandlerTests.cs
            ├── Fixtures/
            │   ├── DbContainerFixture.cs
            │   ├── IntegrationTestBase.cs
            │   └── IntegrationTestCollection.cs
            └── MyApp.Modules.Sales.IntegrationTests.csproj
```

Folder layout mirrors the production code structure. A reader scanning the test tree should find the test next to where the production code lives.

## Naming style — pick ONE per project

### Style A — Should-When (preferred for behavior tests)

```csharp
[Fact]
public void Should_CreateOrderWithDomainEvent_When_DataIsValid() { /* ... */ }

[Fact]
public void Should_RaiseReferenceAlreadyTaken_When_ReferenceDuplicatedForCustomer() { /* ... */ }
```

The name reads as a sentence describing the test's promise.

### Style B — UnderTest_Scenario_Expected

```csharp
[Fact]
public void Create_WhenReferenceIsEmpty_ReturnsValidationError() { /* ... */ }

[Fact]
public void UpdateReference_WhenNewReferenceSameAsOld_DoesNotUpdateTimestamp() { /* ... */ }
```

The structure makes the SUT method explicit.

### Mixing is forbidden

Inside ONE test class, both styles are forbidden. Inside ONE test project, both styles SHOULD be the same. The recommended default is Style A for behavior tests, with Style B accepted for narrow unit tests of specific methods. Reviewers reject diffs that introduce mixed styles within a class.

## Test class layout

The recommended order inside a test class:

1. `private readonly` fields — dependencies (substitutes, fixtures).
2. Constructor — sets up dependencies.
3. Public tests, grouped by SUT method or behavior.
4. Private helper methods (rare; prefer Builders + Mothers).

```csharp
public sealed class CreateOrderCommandHandlerTests
{
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly AppDbContext _db;
    private readonly CreateOrderCommandHandler _handler;

    public CreateOrderCommandHandlerTests()
    {
        _db = TestDbContextFactory.Create();
        _handler = new CreateOrderCommandHandler(_db, _timeProvider);
    }

    [Fact]
    public async Task Should_ReturnSuccess_When_ReferenceIsUnique() { /* ... */ }

    [Fact]
    public async Task Should_ReturnConflict_When_ReferenceAlreadyExists() { /* ... */ }

    // ... more tests
}
```

## Fixture scope: `IClassFixture` vs `ICollectionFixture`

### `IClassFixture<T>` — one instance per test class

```csharp
public sealed class FooTests : IClassFixture<MyFixture>
{
    public FooTests(MyFixture fixture) { /* ... */ }
}
```

`MyFixture` is constructed BEFORE the first test in `FooTests` and disposed AFTER the last. A DIFFERENT instance is constructed for `BarTests`.

Use when the fixture is cheap to construct (a fake clock, an in-memory cache).

### `ICollectionFixture<T>` — one instance for many classes

```csharp
[CollectionDefinition(IntegrationTestCollection.Name, DisableParallelization = true)]
public sealed class IntegrationTestCollection : ICollectionFixture<DbContainerFixture>
{
    public const string Name = "Integration";
}

[Collection(IntegrationTestCollection.Name)]
public sealed class FooTests
{
    public FooTests(DbContainerFixture fixture) { /* ... */ }
}

[Collection(IntegrationTestCollection.Name)]
public sealed class BarTests
{
    public BarTests(DbContainerFixture fixture) { /* ... */ }
}
```

ONE `DbContainerFixture` is constructed BEFORE any test in any class belonging to the collection. The container is shared.

Use when the fixture is expensive (Testcontainers, large data seeding).

The database container is ALWAYS in a collection fixture. NEVER a class fixture.

## Parallelism

xUnit runs test classes in parallel by default. Tests WITHIN a class run sequentially.

For integration tests against a shared DB container, parallelism would cause two tests to step on each other's data inside the shared schema. The fix:

```csharp
[CollectionDefinition(IntegrationTestCollection.Name, DisableParallelization = true)]
```

Parallelism stays ON for:
- Unit tests (no shared state).
- Functional tests that use SEPARATE WebApplicationFactory instances and DBs (rare).

`DisableParallelization` is per-collection. Outside the integration collection, parallelism remains enabled.

## Test discovery and tagging

xUnit supports `[Trait]` attributes for categorization:

```csharp
[Fact]
[Trait("Category", "Slow")]
public async Task Should_HandleLargePagination() { /* ... */ }
```

Filter from the CLI:

```powershell
dotnet test --filter "Category!=Slow"          # exclude slow tests during inner loop
dotnet test --filter "Category=Slow"           # only run slow tests on nightly CI
```

Common traits:
- `Category=Slow` for tests > 5 seconds.
- `Category=External` for tests that hit an external service in CI.
- `Layer=Unit|Integration|Functional` (rare — folder structure usually suffices).

## Coverage (optional)

Coverlet is configured per test project via NuGet:

```xml
<PackageReference Include="coverlet.collector" />
```

Collect from CLI:

```powershell
dotnet test --collect:"XPlat Code Coverage" --results-directory ./coverage
```

Generate a report (requires `dotnet tool install --global dotnet-reportgenerator-globaltool`):

```powershell
reportgenerator -reports:"./coverage/**/coverage.cobertura.xml" -targetdir:./coverage/report -reporttypes:Html
```

Coverage targets are deliberately NOT set as percentages — chasing a number rewards trivial tests. Reviewers ask "what tests would have caught the bugs we shipped?" instead.

## CI integration

Minimal `dotnet test` invocation suffices. Three guidelines:

1. **Run unit tests first** (fast). Fail the build if they fail before paying for integration tests.
2. **Cache the database Docker image** so cold-start happens once per runner, not per build.
3. **Disable Testcontainers reuse on CI** — the container should be torn down between jobs:

   ```powershell
   $env:TESTCONTAINERS_REUSE_ENABLE = "false"
   ```

Sample multi-stage CI job:

```yaml
- name: Unit tests
  run: dotnet test tests/Modules/**/UnitTests --no-restore

- name: Integration tests
  env:
    TESTCONTAINERS_REUSE_ENABLE: "false"
  run: dotnet test tests/Modules/**/IntegrationTests --no-restore

- name: Functional tests
  env:
    TESTCONTAINERS_REUSE_ENABLE: "false"
  run: dotnet test tests/**/FunctionalTests --no-restore
```

## What good test organization feels like

- A failure message names the test class, the method, and the assertion line. The class name maps to the SUT folder; the method name describes the scenario.
- A reviewer who knows the production code can predict where the test lives within seconds.
- Adding a feature adds tests to ONE folder and (if integration) ONE existing collection. No fixture rewiring.
- The first test of a new module follows the existing pattern; the dev doesn't reinvent fixtures.
