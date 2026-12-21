---
name: dotnet-testing
description: "Trigger: unit test, integration test, functional test, xUnit, AwesomeAssertions, NSubstitute, Testcontainers, WebApplicationFactory, slow test suite. .NET testing conventions."
license: MIT
metadata:
  author: scaffolds
  version: "2.0"
---

## Activation Contract

- Writing unit, integration, or functional tests in .NET.
- Setting up fixtures, database containers, auth bypass, data builders, or cleanup.
- Diagnosing a slow, flaky, or connection-starved test suite.
- Asserting large output (Verify) or mocking an external HTTP API (WireMock).

## Hard Rules

- xUnit only — never NUnit or MSTest. On .NET 10 the runner is Microsoft.Testing.Platform; the SDK no longer supports VSTest mode.
- Assertions: **AwesomeAssertions** (Apache 2.0). NEVER FluentAssertions v8+ (commercial). Mocking: NSubstitute, never Moq.
- Real databases via `Testcontainers.X` matching production. NEVER SQLite or EF in-memory — they pass on behaviour the real engine rejects.
- **One container per test ASSEMBLY. One DATABASE per test class**, cloned from a migrated template. Never a container per class; never a migration from scratch per class.
- **A test database is not durable**: `fsync=off`, `synchronous_commit=off`, `full_page_writes=off`, and a raised `max_connections`. Declared in ONE shared place — a fixture never configures a container by hand.
- **Cap the connection pool per host.** Pools are keyed by connection string and outlive the host; uncapped, a parallel suite dies on `53300: too many clients`, which reads as a product bug and is not.
- Never call `NpgsqlConnection.ClearAllPools()` in a parallel suite — it is process-wide and kills other hosts' live connections.
- **Integration tests run in parallel.** A class returns to a serialized collection only when it shares real state (a second tenant in shared tables, a process-wide counter), and the collection must name that state.
- Reset with **Respawn** where classes share one database; prefer a fresh cloned database where they do not.
- Profile before tuning: `--logger trx`, aggregate per class, fix the top of that list. See [suite-performance](references/suite-performance.md).
- A fixed sleep is NOT synchronization — wait for the condition being asserted. See [anti-patterns](references/anti-patterns.md).
- At least one test per cross-module port must run the REAL query; a substitute hides untranslatable LINQ.
- AAA structure, one naming style per project, no testing of private members, no shared mutable state.

## Decision Gates

| Situation | Action |
|---|---|
| Domain entity or value object | Unit test, no mocks. [unit-tests](references/unit-tests.md) |
| Command/query handler | Unit test with NSubstitute; if the only dependency is `DbContext`, integration test instead |
| Repository or EF query | Integration test on the shared container. [integration-tests](references/integration-tests.md) |
| Full HTTP endpoint | `WebApplicationFactory<Program>`. [functional-tests](references/functional-tests.md) |
| Endpoint is `[Authorize]` | TestAuthHandler via `ConfigureTestServices` |
| Class needs its own data | `IClassFixture<TFactory>` + a cloned database |
| Classes genuinely share state | `ICollectionFixture` + `DisableParallelization`, with the reason stated |
| Suite is slow | [suite-performance](references/suite-performance.md) — profile, then fix the top |
| Large or complex output | Verify. [snapshot-testing](references/snapshot-testing.md) |
| External HTTP dependency | WireMock. [external-api-mocking](references/external-api-mocking.md) |
| Plausible bulk data / specific data | Bogus / Builder. [test-data](references/test-data.md) |

## Execution Steps

1. Identify the SUT and its layer; pick the least integrated test that can prove the behaviour.
2. Unit: instantiate directly, substitute only external dependencies.
3. Integration: take the shared container, clone a database for the class, build entities with a Builder, persist through the real `DbContext`.
4. Functional: boot through `WebApplicationFactory`, swap only what must be faked, assert over `HttpClient`.
5. Write AAA with blank-line separation; assert one behaviour per test.
6. Before claiming a guard works, inject the regression and watch it fail. A guard never verified is a guard that passes vacuously.
7. If the suite got slower, profile it — do not guess.

## Output Contract

- Test classes mirroring production folder structure, `sealed`.
- Fixtures on the correct lifecycle, with any serialization justified in the collection definition.
- No hand-built containers; every fixture builds from the shared declaration.
- New or changed rules recorded here, not in a comment in one test file.

## Out of Scope

- .NET Aspire `DistributedApplicationTestingBuilder` (only with Aspire orchestration).
- NBomber load testing (commercial for team use).

## References

- [Suite performance](references/suite-performance.md)
- [Unit tests](references/unit-tests.md)
- [Integration tests](references/integration-tests.md)
- [Functional tests](references/functional-tests.md)
- [Test data](references/test-data.md)
- [Test organization](references/test-organization.md)
- [Anti-patterns](references/anti-patterns.md)
- [Snapshot testing](references/snapshot-testing.md)
- [External API mocking](references/external-api-mocking.md)

> Architecture/enforcement tests (NetArchTest) are architecture governance — see `vsa-architecture`.
