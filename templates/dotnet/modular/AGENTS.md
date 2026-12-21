# App.Template: modular monolith

One application to deploy, split into business areas that cannot touch each other's insides.

```text
src/App.Template.Api              Connects the modules; has no features
src/App.Template.SharedKernel     Technical pieces: Result, HTTP, outbox. No business rules
src/Modules/<Module>/
  App.Template.Modules.<Module>             Domain, Features, Persistence. All internal
  App.Template.Modules.<Module>.Contracts   The only part other modules can see
```

Read [docs/conventions.md](docs/conventions.md) too.

## Why this architecture

Each area evolves on its own, with its own database schema, and you still deploy and debug one application. The price: modules cannot join each other's tables, and what happens between them is not immediate.

Inside, a module is organized in vertical slices.

## How modules communicate

When something in one module matters to another:

1. The entity calls `Raise(...)` with a **domain event**: a past-tense fact, internal to the module.
2. The module's `OutboxDbContext.ToIntegrationEvent` decides whether it leaves the module, and as which **integration event** from its `.Contracts` project.
3. Saving writes the change and the event in the same transaction. The event waits in the `outbox_messages` table of the module.
4. `OutboxProcessor` delivers it about a second later.
5. The other module handles it with an `IIntegrationEventHandler<T>`, registered with `AddIntegrationEventHandler`.

**An event can arrive twice, or after a later one.** Handlers must tolerate it, for example by storing the `EventId` with a unique index. A failed delivery is retried up to 10 times, waiting longer each time.

**After 10 attempts a person has to act.** The event stays in the outbox with its error, the log has a critical entry, and `/health/ready` answers `Degraded`, still with a 200. Monitor that text. Once the cause is fixed, deliver it again with `UPDATE <schema>.outbox_messages SET attempts = 0, next_attempt_on = now() WHERE id = '<id>'`.

**An event without a handler is a failure**, so that none is lost in silence. Return null in `ToIntegrationEvent` until some module needs it.

**Each integration event has a stable name**, written as `[IntegrationEventName("<module>.<what-happened>")]` on its class. The outbox stores that name and not the class, so the class can be renamed or moved. Do not change the name, and make any new property optional: there may be events waiting with the old shape.

If a module needs data from another right now, put an interface in the owner's `Contracts` project and implement it inside the owner.

## Add a feature

Same as a vertical slice: a folder in `Features/<Feature>/` with its handler and endpoint. Both are discovered automatically. Keep the classes `internal`.

## Add a module

1. Create `src/Modules/<Name>/App.Template.Modules.<Name>` with a public `<Name>Module : IModule`. Everything else is internal. `Register` calls `AddModuleDbContext` and `AddFeatures`.
2. Give it a `DbContext` with its own schema: inherit `OutboxDbContext` and call `AddOutbox` if it emits events, or `ModuleDbContext` if it does not.
3. Add a `.Contracts` project only when another module needs something from it.
4. Reference it from `App.Template.Api` and add it to `AddModules(...)` in `Program.cs`.
5. Add the projects to `App.Template.slnx`. `ModuleTests` finds the module by itself.

## Rules

- A module knows other modules only through `.Contracts`. `ModuleTests` checks it.
- A module exposes only its `IModule` class. `ModuleTests` checks it.
- Every integration event has a unique name, written as `<module>.<what-happened>` in lowercase with hyphens. `ModuleTests` checks it.
- A module has one public `<Name>Module`, its `DbContext` inherits `ModuleDbContext` (or `OutboxDbContext`), and a feature is `Features/<Feature>/` with its `<Feature>Handler` and `<Feature>Endpoint`. `ModuleTests` checks it.
- `.Contracts` and `SharedKernel` never know a module, and `Api` has no features. `ModuleTests` checks it.
- Never read or write another module's schema, not even with SQL.

## Extra skills

| Task | Skill |
|---|---|
| Entities, value objects, aggregates | `dotnet-domain` |
| Commands and queries (ignore the Mediator parts) | `vsa-cqrs` |
| Module boundaries (here a module is one project plus contracts, not four) | `vsa-architecture` |
| Data that crosses modules | `vsa-cross-module` |
| Events, outbox, idempotency | `dotnet-messaging` |
| Queries that need plain SQL | `dotnet-dapper` |
| Retries, strategies, decorators | `dotnet-patterns` |
