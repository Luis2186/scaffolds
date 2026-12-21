---
name: vsa-architecture
description: "Trigger: .NET solution, module, project structure, vertical slices, EF migrations, architecture tests, NetArchTest, module boundaries. Modular Monolith + Vertical Slice Architecture conventions for .NET."
license: MIT
metadata:
  author: scaffolds
  version: "1.0"
---

## Activation Contract

- Bootstrapping a new .NET solution or adding a new module to an existing one.
- Setting up `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, or shared analyzers.
- Deciding project references, module boundaries, or what belongs in `SharedKernel`.
- Organizing a feature inside a module as a vertical slice.
- Enforcing architecture rules with architecture tests (layer deps, module boundaries, naming) as a CI gate.

## Hard Rules

- Root namespace is `{RootNamespace}.*` (replace per project). Namespaces MUST equal the file path. Use file-scoped namespace declarations.
- Layer dependencies: `Domain → 0`, `Application → Domain`, `Infrastructure → Application + Domain`, `Presentation → Application`. `Presentation` MUST NOT reference `Infrastructure`.
- Modules MUST NOT reference another module's internals. Cross-module sync calls go through `Module Public Contracts`; cross-module async goes through `Integration Events`.
- Schema source of truth is EF Core code-first. NO external `.sql` DDL files. Raw `migrationBuilder.Sql(...)` is allowed ONLY for triggers, virtual / computed columns, GRANTs, or DCL the chosen provider cannot model.
- DB invariants are enforced in `Domain`. Use check constraints via Fluent API for safety nets; do not rely on triggers for business rules.
- Mapping is manual using `internal static class XMappingExtensions` co-located with the feature. NEVER AutoMapper, Mapster, or reflection-based mappers.
- Database provider and DDL grants policy are project decisions documented in the project overrides (e.g. `CLAUDE.md`). If the project uses split-schema permissions, the migrations runner connects as the schema owner and the host connects as the app role.
- Central Package Management is mandatory. Versions in `Directory.Packages.props` MUST be explicit (no `*` wildcards).
- `NuGetAudit` MUST be enabled at the solution level with `AuditMode=direct` and `AuditLevel=moderate`.
- `{RootNamespace}.ArchitectureTests` enforces layer + module rules from day 1. New module → new test.
- Host type is stateless REST API. NO Razor, NO Blazor, NO server-rendered views, NO session middleware.

## Decision Gates

| Need | Action |
|---|---|
| New solution | Apply [project-setup](references/project-setup.md) end-to-end. |
| New module | Create 4 csprojs (Domain, Application, Infrastructure, Presentation). Skeleton: [assets/new-module-skeleton.txt](assets/new-module-skeleton.txt). |
| New feature in module | Vertical slice under `Application/{Aggregate}/{Feature}/`. See [module-internal-structure](references/module-internal-structure.md). |
| Cross-module sync read | Module Public Contract interface. See [cross-module-communication](references/cross-module-communication.md). |
| Cross-module async reaction | Integration event via outbox. See [cross-module-communication](references/cross-module-communication.md). |
| Shared abstraction | Add to `{RootNamespace}.SharedKernel` only if truly cross-cutting AND contains zero business logic. |
| Schema change | `dotnet ef migrations add {Name}` in the module's Infrastructure project. Review generated SQL. Use `Sql(...)` only for provider-specific constructs EF cannot model. |
| Enforcing layer/module/naming rules | architecture tests → `references/architecture-tests.md` |

## Execution Steps

1. For a new solution: follow [project-setup](references/project-setup.md) (sln, host, sharedkernel, archtests, Directory.Build.props, Directory.Packages.props, .editorconfig, SonarAnalyzer, docker-compose).
2. For a new module: create the 4 layer csprojs per [solution-structure](references/solution-structure.md), wire references per Hard Rules, add `DependencyInjection.cs` exposing `Add{Module}Module(IServiceCollection, IConfiguration)`, place an `AssemblyReference` marker in Presentation and Infrastructure, register in `Program.cs`.
3. For a new feature: create the slice folder, write `Command`/`Query` + `Handler` + `Validator` + `Request` + `Response` + `MappingExtensions`, expose via the project's chosen endpoint style (Controller under `Presentation/{Resource}Controller.cs` OR Minimal API endpoint — see [vsa-api](../vsa-api/SKILL.md) §Endpoint Style).
4. For a schema change: define/update entity + Fluent API configuration in Infrastructure, run `dotnet ef migrations add {Name}` against the module's `DbContext`, review the generated migration, add `migrationBuilder.Sql(...)` only for provider-specific constructs EF cannot model.
5. Update `{RootNamespace}.ArchitectureTests` whenever a new module boundary or layer rule is introduced.

## Output Contract

- New or modified `.csproj` files with correct references.
- `DependencyInjection.cs` per module and registration in `Program.cs`.
- `{RootNamespace}.ArchitectureTests` updated if module boundary or layer rule changed.
- Migration file under `Infrastructure/Persistence/Migrations/` if schema changed.

## References

- [Solution structure](references/solution-structure.md)
- [Project setup](references/project-setup.md)
- [Module internal structure](references/module-internal-structure.md)
- [Database strategy](references/database-strategy.md)
- [Module registration](references/module-registration.md)
- [Cross-module communication](references/cross-module-communication.md)
- [Anti-patterns](references/anti-patterns.md)
- [Rationale](references/rationale.md)
- [Architecture tests (NetArchTest)](references/architecture-tests.md)
