# App.Template: Vertical Slice Architecture

Code is grouped by what it does, not by its technical type. What changes together lives together.

```text
src/App.Template.Api
  Features/<Entities>/<Feature>/   One feature: endpoint, handler, and validator if it has input
  Domain/<Entities>/               Entities with the rules that several slices share
  Persistence/                     DbContext and mappings
  Http, Hosting, Results           Cross-cutting pieces
```

Read [docs/conventions.md](docs/conventions.md) too.

## Why this architecture

Adding or changing a feature touches one folder. The price: some repetition between slices, and discipline to keep shared code small.

## Commands and queries (CQRS)

Every slice is one or the other. It is the same database and the same project; only the shape changes.

- **Command**: changes something. It loads the entity, calls its rule and saves.
- **Query**: reads something. It selects only the columns it returns, without loading the entity.

## Add a feature

1. New entity: add it to `Domain/<Entities>`, map it in `Persistence`, expose it in `AppDbContext`, and create the migration.
2. Create `Features/<Entities>/<Feature>/<Feature>Handler.cs`. Classes named `*Handler` are registered automatically.
3. Add `<Feature>Endpoint.cs`, a class that implements `IApiEndpoint`. It is discovered automatically too.
4. If it has input, add a command and its validator, and call `.WithValidation<T>()`.
5. Test the rule on the entity and the route in `IntegrationTests`.

## Rules

- A slice never uses another slice. `SliceTests` checks it.
- `Domain` does not know features, EF Core or HTTP. `SliceTests` checks it.
- A feature is `Features/<Entities>/<Feature>/` with its `<Feature>Handler` and `<Feature>Endpoint`, and its validator if it has input. The DbContext and mappings are in `Persistence`, the entities in `Domain`. `StructureTests` checks it.
- Repeat twice before sharing. Move code to `Domain` when it is a business rule, not because it looks similar.
- No repositories: the handler uses the `DbContext` directly. `StructureTests` checks it.

## Extra skills

| Task | Skill |
|---|---|
| Entities, value objects, aggregates | `dotnet-domain` |
| Commands and queries (ignore the Mediator parts) | `vsa-cqrs` |
| Queries that need plain SQL | `dotnet-dapper` |
| Retries, strategies, decorators | `dotnet-patterns` |

## When to move on

The feature folders form groups with their own language and rules: turn each group into a module.
