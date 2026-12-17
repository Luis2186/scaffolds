# Solution Structure

Authoritative tree for a modular monolith .NET solution. Every project lives under `src/` or `tests/`. Names are exact and case-sensitive. Replace `{RootNamespace}` with your project's root namespace (e.g. `MyApp`).

```
{RepoRoot}/
├── {RootNamespace}.sln
├── Directory.Build.props
├── Directory.Packages.props
├── .editorconfig
├── docker-compose.yml
├── src/
│   ├── {RootNamespace}.Host/                                # Composition root: Program.cs, appsettings.*, module wireup
│   │   ├── {RootNamespace}.Host.csproj
│   │   ├── Program.cs
│   │   ├── appsettings.json
│   │   ├── appsettings.Development.json
│   │   ├── Extensions/
│   │   │   └── ModuleRegistrationExtensions.cs
│   │   └── Properties/launchSettings.json
│   │
│   ├── {RootNamespace}.SharedKernel/                        # Cross-cutting primitives only — NO business logic
│   │   ├── {RootNamespace}.SharedKernel.csproj
│   │   ├── Domain/
│   │   │   ├── Entity.cs
│   │   │   ├── ValueObject.cs
│   │   │   ├── IDomainEvent.cs
│   │   │   └── AggregateRoot.cs
│   │   ├── Application/
│   │   │   ├── Result.cs
│   │   │   ├── Error.cs
│   │   │   ├── ErrorType.cs
│   │   │   ├── ICommand.cs
│   │   │   ├── IQuery.cs
│   │   │   ├── ICommandHandler.cs
│   │   │   └── IQueryHandler.cs
│   │   └── Infrastructure/
│   │       └── ICacheService.cs
│   │   # Clock abstraction: .NET 8+ TimeProvider (built-in). NO custom IDateTimeProvider.
│   │   # Registered in Host as `services.AddSingleton(TimeProvider.System)`.
│   │
│   ├── {RootNamespace}.Migrations/                          # Console app: runs DDL with schema-owner credentials
│   │   ├── {RootNamespace}.Migrations.csproj
│   │   └── Program.cs
│   │
│   └── Modules/
│       ├── {Module1}/                                       # e.g. Sales, Catalog — replace with the actual bounded context
│       │   ├── {RootNamespace}.Modules.{Module1}.Domain/
│       │   ├── {RootNamespace}.Modules.{Module1}.Application/
│       │   ├── {RootNamespace}.Modules.{Module1}.Infrastructure/
│       │   └── {RootNamespace}.Modules.{Module1}.Presentation/
│       │
│       └── {Module2}/                                       # e.g. Audit — typically cross-cutting via integration events
│           ├── {RootNamespace}.Modules.{Module2}.Domain/
│           ├── {RootNamespace}.Modules.{Module2}.Application/
│           ├── {RootNamespace}.Modules.{Module2}.Infrastructure/
│           └── {RootNamespace}.Modules.{Module2}.Presentation/
│           # Optional (NOT day-1): {RootNamespace}.Modules.{Module2}.PublicContracts/
│           #   Add ONLY when another module needs cross-module data from this one.
│           #   Contains only interfaces + DTOs — no implementation, no EF, no business logic.
│           #   See references/cross-module-communication.md §When to introduce PublicContracts.
│
tests/
    ├── {RootNamespace}.ArchitectureTests/                   # NetArchTest — enforces Hard Rules in CI
    │   └── {RootNamespace}.ArchitectureTests.csproj
    ├── {RootNamespace}.IntegrationTests/                    # cross-module integration via WebApplicationFactory + Testcontainers
    │   └── {RootNamespace}.IntegrationTests.csproj
    └── Modules/
        ├── {Module1}/
        │   ├── {RootNamespace}.Modules.{Module1}.UnitTests/
        │   └── {RootNamespace}.Modules.{Module1}.IntegrationTests/
        └── {Module2}/
            ├── {RootNamespace}.Modules.{Module2}.UnitTests/
            └── {RootNamespace}.Modules.{Module2}.IntegrationTests/
```

## Module growth path

Start with the smallest number of modules that fits the domain. Other bounded contexts can live INSIDE a parent module as folders until they earn their own module — keeping the boundary as a folder is cheaper than as a csproj.

Split criteria — promote a folder to a module when ALL of these are true:

- The folder has ≥ 5 endpoints of its own.
- Its aggregates do not share write-side transactions with the rest of the parent module.
- It has at least one feature that would benefit from independent deployment, scaling, or ownership.

Promoting a folder to a module is a mechanical refactor: create the four csprojs, move the files, wire the DI registration, add the architecture test. The Hard Rules and conventions do not change — only the boundary's enforcement strength does (folder boundaries are by convention; csproj boundaries are by compiler).

## Project reference matrix

```
{RootNamespace}.Host
├── references all Modules' Presentation csprojs
├── references all Modules' Infrastructure csprojs (for DI wireup ONLY)
└── references {RootNamespace}.SharedKernel

{RootNamespace}.Modules.{X}.Presentation
├── references {RootNamespace}.Modules.{X}.Application
└── references {RootNamespace}.SharedKernel

{RootNamespace}.Modules.{X}.Infrastructure
├── references {RootNamespace}.Modules.{X}.Application
├── references {RootNamespace}.Modules.{X}.Domain
└── references {RootNamespace}.SharedKernel

{RootNamespace}.Modules.{X}.Application
├── references {RootNamespace}.Modules.{X}.Domain
└── references {RootNamespace}.SharedKernel

{RootNamespace}.Modules.{X}.Domain
└── references {RootNamespace}.SharedKernel    (only for primitives like Entity, ValueObject)

{RootNamespace}.Migrations
└── references all Modules' Infrastructure csprojs (for DbContexts)
```

## Namespace = path rule

Every `.cs` file's namespace MUST match its folder path, file-scoped:

```csharp
// File: src/Modules/Sales/{RootNamespace}.Modules.Sales.Application/Orders/CreateOrder/CreateOrderCommand.cs
namespace {RootNamespace}.Modules.Sales.Application.Orders.CreateOrder;

public sealed record CreateOrderCommand(Guid CustomerId, string Reference, string? Notes)
    : ICommand<Guid>;
```

This rule is enforced by `{RootNamespace}.ArchitectureTests`.

## What does NOT exist

- `db/schema/*.sql` — discarded. EF Core code-first is the single source of truth.
- `wwwroot/`, `Views/`, `Pages/` — Host is REST-only.
- A "Common" or "Shared" project per module — there is only `{RootNamespace}.SharedKernel` at the solution root.
- `Mappers/` folders — mapping extensions live next to the feature that uses them.
