# Anti-Patterns

Consolidated list of test mistakes the codebase MUST refuse. Each entry pairs the mistake with the cost.

## Libraries and tooling

### ❌ FluentAssertions v8 or later
v8 moved to a commercial license (Xceed dual license, Jan 2025). The convention is **AwesomeAssertions** (Apache 2.0 community fork of FA v7) as the default. The original FluentAssertions v7 pinned indefinitely is the accepted fallback. NEVER upgrade to v8+ or mix both libraries within the same test project.

### ❌ Moq
SponsorLink telemetry controversy + intrusive licensing prompts. NSubstitute covers every legitimate use case.

### ❌ NUnit, MSTest, or xUnit v1
The team standardizes on xUnit v2/v3. Mixing frameworks complicates CI and IDE integration.

### ❌ AutoFixture
Adds magic that hides assertions. The Builder + Bogus combo is more explicit and easier to reason about.

### ❌ Specflow / Reqnroll / Gherkin BDD frameworks
Useful in some contexts; when there is no business analyst stakeholder writing scenarios, the ceremony exceeds the value. Plain xUnit tests are the convention.

### ❌ SQLite in-memory, EF in-memory provider, or any non-Oracle store for integration tests
The behaviors differ from Oracle. Tests pass on the substitute and fail in production. ALWAYS Testcontainers Oracle.

### ❌ Mocking `DbContext`
`Substitute.For<AppDbContext>()` is technically possible and almost always wrong. The mock cannot replicate EF tracking, projection, or query translation. Integration tests with a real DB are the right tool.

## Structure and naming

### ❌ Test names like `Test1`, `MyTest`, `Works`, `OK`
The name must describe the scenario and the expected behavior. If you have to read the test body to understand the test, the name failed.

### ❌ Mixing naming styles in one class
Decide between Should-When and UnderTest_Scenario_Expected. Stick with the choice within a project area.

### ❌ Tests outside the production folder layout
If `Sales/Orders/CreateOrder/CreateOrderCommandHandler.cs` exists in production, the test lives at `tests/Modules/Sales/UnitTests/Application/Orders/CreateOrder/CreateOrderCommandHandlerTests.cs`. Predictable location, predictable diff.

### ❌ Test files containing tests for multiple SUTs
One test class per production class. Splitting "by feature" across multiple SUTs makes failures harder to triage.

### ❌ Public test classes when internal would do
The project default is `internal sealed class TFooTests`. xUnit discovers internal classes when `InternalsVisibleTo` is set or via xUnit's default behavior. Public is reserved for tests that other test assemblies legitimately need.

## Fixtures and lifecycle

### ❌ `IClassFixture<DbContainerFixture>` instead of `ICollectionFixture`
Spinning a new database container per class wastes minutes × N classes. ALWAYS use a collection fixture.

### ❌ Forgetting `DisableParallelization = true` on the integration collection
Two tests running concurrently against the shared schema clobber each other. The flake is sneaky — passes locally with a slow disk, fails on CI with a fast one.

### ❌ Applying migrations via `context.Database.MigrateAsync()` inside the fixture when production uses a dedicated runner
When production applies migrations via a separate runner (with elevated DDL credentials), tests should match. Direct `MigrateAsync` from the test app masks permission bugs.

### ❌ Dropping the container between tests
Container start/stop costs minutes. Reset DATA with Respawn, leave the container running.

### ❌ Forgetting `Respawn` and watching tests accumulate cruft
Tests that pass independently fail when run in a different order. The fixture's `InitializeAsync` MUST reset the DB.

### ❌ One `WebApplicationFactory` instance per test (not per class)
Bootstrapping `Program.cs` for every test is wasteful. `IClassFixture<AppFactory>` keeps it per class.

## Test bodies

### ❌ Missing AAA structure with blank-line separators
The reader cannot tell which line is Arrange and which is Act. Always:

```csharp
[Fact]
public async Task Should_Foo_When_Bar()
{
    // Arrange
    var x = ...;

    // Act
    var result = await x.DoAsync();

    // Assert
    result.Should().Be(...);
}
```

`// Arrange`, `// Act`, `// Assert` comments are optional when the blank lines are present and the structure is obvious. If you need the comments to spot the structure, the test is too dense — split.

### ❌ Multiple unrelated assertions in one test
One BEHAVIOR per test. FluentAssertions chains are fine for multiple properties of the SAME outcome (`response.Headers.Location.Should().NotBeNull(); response.StatusCode.Should().Be(...)` is acceptable in functional tests). Asserting two unrelated outcomes in one test makes the failure unclear.

### ❌ Hardcoded magic values without context
```csharp
var order = Order.Create(/* ... */, 0.7, 14);
```
What do `0.7` and `14` mean? Use named constants or builder method names: `WithDiscountRate(0.7).WithGracePeriodDays(14)`.

### ❌ `Thread.Sleep(...)` waiting for async work
Use `await Task.Delay(...)` if you genuinely must wait. Almost always, the right answer is to await the actual signal (a completion task, a polling predicate via `Eventually(...)`).

### ❌ Time-dependent assertions using `DateTime.Now`
`DateTimeOffset.UtcNow` changes between Arrange and Assert. Pin a `DateTimeOffset` value and inject it via `TimeProvider` (use `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing` in tests).

### ❌ Tests that depend on execution order
Order is not guaranteed. Each test must set up its own state.

### ❌ Tests that depend on environment variables they don't set
The test reads `Environment.GetEnvironmentVariable("X")`. The variable is set on the dev's machine and unset on CI. The test passes locally and fails in CI for no obvious reason.

## Data

### ❌ Using the same Builder for input AND expected
A bug in the Builder silently passes both sides. Build expected from primitives.

### ❌ Bogus without a fixed seed when assertions depend on generated values
Tests pass locally and fail on CI because the generated data is different.

### ❌ Bogus when the test asserts SPECIFIC values
Bogus is for bulk plausible data. If the test cares about exact values, use a Builder or Mother.

### ❌ Test data with placeholder strings like `"foo"`, `"bar"`, `"x"`
The failure message is unreadable. Use plausible names: `"payments"`, `"billing-team"`.

### ❌ Hardcoded GUIDs without semantic IDs in Mother
```csharp
var team = Team.Create(Guid.Parse("11111111-1111-1111-1111-111111111111"), ...);
```
The GUID has no meaning. Mother methods using sequential GUIDs are fine; tests that repeat them should pull from the Mother.

## Mocking

### ❌ `Substitute.For<ConcreteClass>()`
NSubstitute can mock concrete classes via virtual methods, but doing so couples the test to the implementation. Mock interfaces only.

### ❌ Over-specified mock setups
```csharp
_repository
    .GetByIdAsync(specificId, specificCt)   // exact match required
    .Returns(system);
```
Use `Arg.Any<T>()` unless the argument value is part of the behavior under test. Over-specification breaks tests for unrelated refactors.

### ❌ Verifying every interaction
Asserting `_repository.Received(1).Add(...)` is fine. Asserting `_logger.Received(1).LogInformation(...)` couples the test to logging implementation. Test outcomes, not interactions, where possible.

### ❌ Mock-heavy "unit tests" that pass with 0 production code
If the test reads as "the handler called the repository which called the unit of work", it isn't testing behavior. It is testing the interaction graph. Either move to an integration test (real DB) or test the OUTPUT (the Result, the persisted state).

## Assertions

### ❌ `Assert.True(condition)` instead of FluentAssertions
The failure message says "expected true, was false". Useless. `condition.Should().BeTrue("because X")` produces a usable message.

### ❌ `.Should().Be(true)` / `.Should().Be(0)` / `.Should().Be(null)`
Specific matchers exist: `.Should().BeTrue()`, `.Should().BeEmpty()`, `.Should().BeNull()`. They produce clearer failures.

### ❌ Comparing entire entity graphs with `.Should().BeEquivalentTo(...)`
Slow on large graphs and brittle to non-essential changes. Assert on the specific properties the test cares about.

### ❌ `.Should().BeEquivalentTo(expected)` with `excluding(...)` for half the properties
If you have to exclude six properties to make the comparison pass, the test is asserting on the WRONG things. Rewrite to assert directly on the properties that matter.

### ❌ Asserting on log output
Logs are an observation, not behavior. Tests that assert "the logger was called with X" couple to formatting details that change. The exception: a stakeholder genuinely depends on a specific log format (audit log, security event), which is rare.

## What tests should NOT do

### ❌ Test trivial code (getters, setters, DTOs)
The compiler is the test. Adding a unit test for `public string Name { get; private set; }` is busy-work.

### ❌ Test framework behavior (EF model building, ASP.NET routing)
Microsoft tests those. Trust the framework; test YOUR code's interaction with it via integration/functional tests.

### ❌ Test private methods through reflection
The private method exists because it should not be tested directly. Test the public surface that calls it.

### ❌ Test for "should not throw" with no actual assertion
```csharp
[Fact]
public void Should_NotThrow()
{
    var act = () => SomeMethod();
    act.Should().NotThrow();
}
```
This passes when the method does NOTHING. Assert on the OUTPUT, not the absence of an exception.

## Synchronization and counting

### ❌ A fixed sleep used as synchronization
`Task.Delay(300)` after starting a background worker is a guess about how long its cycle takes: on a
loaded machine it is too short and the test fails on an effect that was merely late; on an idle one
it is wasted time. Wait for the CONDITION the test is about to assert, with a generous budget and a
short poll interval, and let the assertions report what is missing. A worker stopped right after the
sleep makes it worse — anything still in flight never lands.

### ✅ A bounded exposure is not a sleep
`await Task.Delay(150)` that exists so a worker runs approximately ONE cycle — leaving a message at
one failed attempt, say — is a legitimate parameter: there the duration IS the thing under test. Say
so in a comment, or the next reader converts it into a wait and inverts the test.

### ❌ Asserting an exact count of network requests against a retrying client
A retry on a dropped connection is correct production behaviour, so under load the count is inflated
and the test fails for a reason it was never about. Assert the retry RULE where it is decided — over
the pipeline, with no socket — and keep the integration test for the end-to-end outcome.

### ❌ Standing in for a cross-module port with a substitute, then trusting the query
A substitute never runs the real LINQ, so an untranslatable expression (a value object dereferenced
inside `EF.Functions`, say) compiles, passes every test, and 500s in production. At least one test
per port must execute the real query against the real database.
