# App.Template: Clean Architecture

The business rules are at the center and depend on nothing. Onion Architecture is the same idea with other names.

```text
src/App.Template.Domain          Entities with their rules, errors, repository interfaces
src/App.Template.Application     One folder per use case: command, validator, handler
src/App.Template.Infrastructure  DbContext and repositories: implements the Domain interfaces
src/App.Template.Api             HTTP, and the place where everything is connected
```

Read [docs/conventions.md](docs/conventions.md) too.

## Why this architecture

Rules can be tested without a database and survive changes of technology. The price: more projects, interfaces and mapping, which only pays off when the rules are complex.

The key is where interfaces live: `Domain` defines `I<Entity>Repository` and `Infrastructure` implements it, so the dependency points inward.

## Add a use case

1. Put the entity, its errors and its repository interface in `Domain/<Entities>`. The rule is a method of the entity that returns a `Result`.
2. Create `Application/<Entities>/<UseCase>/<UseCase>Handler.cs`: load, call the entity, save. Classes named `*Handler` are registered automatically.
3. Implement the repository and the mapping in `Infrastructure/Persistence`, register the repository in `Infrastructure/DependencyInjection.cs`, and create the migration.
4. Add `Api/Endpoints/<Entities>/<UseCase>Endpoint.cs`, a class that implements `IApiEndpoint`. It is discovered automatically.
5. Test the rule on the entity, the handler with a substitute repository, and the route in `IntegrationTests`.

## Rules

- `Domain` depends only on .NET. `Application` knows neither EF Core nor HTTP. `DependencyTests` checks both.
- `Infrastructure` does not know `Api`. Repository interfaces are in `Domain` and their implementations in `Infrastructure`. Handlers are `Application/<Entities>/<UseCase>/<UseCase>Handler.cs`, validators are in `Application`, endpoints are `Api/Endpoints/<Entities>/<UseCase>Endpoint.cs`, and the DbContext and mappings are in `Infrastructure`. `StructureTests` checks it.
- The rule lives in the entity. A handler coordinates; it does not decide.
- Add an interface when the dependency must point inward, not for every class.

## Extra skills

| Task | Skill |
|---|---|
| Entities, value objects, aggregates | `dotnet-domain` |
| Retries, strategies, decorators | `dotnet-patterns` |

## When to move on

- Several business areas start to mix: split them into modules.
- Most use cases have no rules: this structure is costing more than it gives.
