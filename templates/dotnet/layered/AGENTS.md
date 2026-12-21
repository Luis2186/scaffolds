# App.Template: layered architecture

Three layers, and each one calls only the one below.

```text
src/App.Template.Api        HTTP: routes and status codes
src/App.Template.Business   Services with the rules, requests, responses, validators
src/App.Template.Data       Entities, DbContext, repositories
```

Read [docs/conventions.md](docs/conventions.md) too.

## Why this architecture

It is the simplest one to follow when the system mostly saves and shows data. The price: business rules depend on the database model, because `Business` references `Data`.

## Add an operation

1. New entity: add it to `Data/Entities`, map it in `Data/Configurations`, expose it in `AppDbContext`, and create the migration.
2. Add its repository in `Data/Repositories` and register it in `Data/DependencyInjection.cs`.
3. Add the method to `Business/<Entities>/<Entity>Service.cs`, with its rule. Return `Result` if it can be refused. Register new services in `Business/DependencyInjection.cs`.
4. Map the route in `Api/Endpoints/<Entity>Endpoints.cs`, a class that implements `IApiEndpoint`. It is discovered automatically.
5. Test the rule in `UnitTests` and the route in `IntegrationTests`.

## Rules

- `Data` knows nobody. `Business` does not know HTTP. `LayerTests` checks both.
- Each kind of class is where step 1 to 4 above put it: endpoints in `Api/Endpoints` named `*Endpoints`, services in `Business/<Entities>`, validators in `Business`, repositories in `Data/Repositories`, mappings in `Data/Configurations`, entities in `Data/Entities`. `StructureTests` checks it.
- Endpoints have no rules, and repositories have no rules.
- A service that grows past a handful of operations is a sign to split it.

## When to move on

- The same rule starts appearing in several services, or entities end up in invalid states: move the rules into the entities, as Clean Architecture does.
- Services grow with operations that have nothing in common: group by feature, as Vertical Slice does.
