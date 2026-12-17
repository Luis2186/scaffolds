# Anti-Patterns

Consolidated list of architectural mistakes the codebase MUST refuse. Each entry includes the why — the rule alone is not enough; understanding the cost is.

Some entries are mirrored in other references (e.g. mapping anti-patterns also appear in `module-internal-structure.md`). The duplication is intentional — this file is the single point of reference for a fast "did I just do something wrong?" check.

## Solution and project structure

### ❌ Folders pretending to be modules
Putting `Modules/{Module}/...` as folders inside `{RootNamespace}.Host` instead of separate csprojs. The compiler does NOT prevent cross-module references between folders. Boundaries decay as the team grows.

### ❌ Renaming `{RootNamespace}.Host` to `{RootNamespace}.Web` or `{RootNamespace}.WebApp`
The Host name leaves room for future siblings (`{RootNamespace}.Worker`, `{RootNamespace}.Cli`) without renaming everything later. "Web/WebApp" implies server-rendered HTML and locks the name.

### ❌ Adding a `Common` or `Shared` folder per module
There is only ONE shared kernel at the solution root: `{RootNamespace}.SharedKernel`. Per-module "Common" folders become dumping grounds.

### ❌ Creating projects without adding them to the sln
A csproj that exists on disk but is missing from `{RootNamespace}.sln` does NOT build in CI. Always `dotnet sln add` immediately after creation.

## Module boundaries

### ❌ Module A referencing Module B's `Domain`, `Application`, or `Infrastructure`
Modules MUST be opaque to each other. The only allowed cross-module reference is `{RootNamespace}.Modules.B.PublicContracts.csproj` — and only when there is a real need.

### ❌ A "god module" containing everything
If a module's `Domain` has 15+ aggregate roots, it isn't a module — it's the absence of one. Split into bounded contexts.

### ❌ Shared `DbContext` across modules
Each module owns its own `{Module}DbContext`. Sharing a DbContext means sharing a transaction, which means coupling lifetimes and cascading every schema change.

### ❌ Shared tables across modules
Tables belong to ONE module. If two modules need the same data, the consuming module either owns its own projection (updated via integration events) or queries the other through `PublicContracts`.

### ❌ Cross-module sync calls chained 3+ deep
Module A calls B, B calls C, C calls D to answer one HTTP request. Either re-design the boundaries or rethink whether D should expose the data closer to A via events.

## Layer dependencies (within a module)

### ❌ `Domain` referencing any NuGet package other than SharedKernel primitives
Domain is pure. No EF Core, no FluentValidation, no logging libraries. If you need something, it's an abstraction in SharedKernel.

### ❌ `Application` referencing EF Core types directly
EF Core types belong to `Infrastructure`. Application talks to `DbContext` as a dependency injected by the module's Infrastructure DI.

### ❌ `Presentation` referencing `Infrastructure`
Presentation only knows about Application (Commands, Queries, DTOs). Wiring the DbContext through to a controller is forbidden.

### ❌ `Infrastructure` referencing another module's `Infrastructure`
Even within the Host, infrastructure cross-references are a boundary violation. Use integration events.

## Internal module organization (Vertical Slices)

### ❌ Horizontal folders in `Application/` (`Services/`, `Interfaces/`, `DTOs/`, `Mappers/`)
Slice by feature, not by technical concern. `CreateOrder/` contains its Command, Handler, Validator, Request DTO, and Mapping extension.

### ❌ "Big mapping class" with methods for every entity
`Application/Mappers/{Module}Mappings.cs` with 30 static methods. Mappings live INSIDE the slice that uses them. Each slice owns its own.

### ❌ Entity classes with public setters
Entities expose factories (`Order.Create(...)`) and behavior methods (`User.Deactivate(...)`). Public setters bypass invariants.

### ❌ Entity classes with public parameterless constructors
The only public constructors entities expose are validated factories. EF Core uses a private/protected parameterless constructor — that's fine.

### ❌ DTOs reused for Request AND Response
Two DTOs always. `CreateXRequest` for input, `XResponse` for output. Reusing one means the consumer believes it can SET fields that are server-controlled.

### ❌ Returning entities directly from queries
Map to a Response DTO explicitly. Returning entities leaks change-tracking state, navigation properties, and internal fields. It also makes renames a breaking API change.

### ❌ Manual mapping with `AutoMapper`, `Mapster`, or any reflection-based mapper
Mapping is part of the contract. Hiding it in convention magic breaks during refactors and turns compile-time mistakes into runtime exceptions.

## Database and EF Core code-first

### ❌ Maintaining a separate `db/schema/*.sql` as source of truth
The schema lives in EF Core entities + Fluent API. Migrations are generated and reviewed. No external DDL files.

### ❌ Using EF Core Migrations to model triggers, virtual columns, or DCL
EF cannot model these. Use `migrationBuilder.Sql("...")` inside the migration, with a comment explaining why.

### ❌ `migrationBuilder.Sql(...)` without an explanatory comment
Every raw SQL block in a migration MUST have a comment saying what EF could not model. Otherwise reviewers cannot judge whether the raw SQL is justified.

### ❌ Adopting a database feature that requires a higher edition than the production target
If production runs Standard Edition / Express / a constrained tier, the project MUST list the FORBIDDEN features for portability in its overrides. Examples: Oracle partitioning, materialized view logs, in-memory column store, VPD; SQL Server Always Encrypted; PostgreSQL extensions not available in the managed offering. Escalate before adopting.

### ❌ Not reviewing auto-generated migrations
Auto-generated migrations are NEVER authoritative. Read them, understand what they do, edit if needed, then commit.

### ❌ Two DbContexts inside the same module
One DbContext per module. Splitting writes vs reads, "summary" vs "detail", or "v1" vs "v2" inside a module is over-engineering.

### ❌ Repository for the sake of repository
An `OrderRepository` that wraps `DbContext.Orders` with `GetByIdAsync` and `AddAsync` adds no value. Use `DbContext` directly until a repository genuinely encapsulates a non-trivial query or transaction pattern.

## Module registration and DI

### ❌ Host directly calling `services.AddDbContext<{Module}DbContext>(...)`
DbContext registration belongs to the module's Infrastructure DI, exposed via `Add{Module}Module(...)`. Host knows the module, not its internals.

### ❌ Module's Application calling `services.AddDbContext<...>`
DbContext is Infrastructure. Application has no business registering it.

### ❌ Reflection-based "module discovery"
`Assembly.GetTypes().Where(t => t.Name.EndsWith("Module"))` is fragile and slow. Each module exposes an explicit `Add{Module}Module(...)` extension; Host calls them by name.

### ❌ A `ModuleBootstrapper` that knows about all modules
Host knows all modules. Modules don't know about each other. A bootstrapper that imports every module breaks the boundary.

### ❌ Injecting `IServiceProvider` to "resolve later"
Service location is an anti-pattern. Use constructor injection. If a circular dependency forces service location, the design is wrong.

### ❌ Splitting DI registration into three files per module (Application / Infrastructure / Presentation)
The boundary is enforced by csproj references and architecture tests. Splitting the DI file triples boilerplate without strengthening any boundary. ONE `DependencyInjection.cs` per module in `Infrastructure`. Split only when the file legitimately grows past ~200 lines with multiple distinct concerns — and then split by CONCERN, not by LAYER.

### ❌ Creating a module per aggregate "for cleanliness"
A module is a Bounded Context, not a folder. If three aggregates share write-side transactions and consistency rules, they belong in the same module. Start with the smallest number of modules that fits the domain; other contexts live as folders inside the parent module until they earn their own (see [solution-structure](solution-structure.md) "Module growth path").

## Cross-module communication

### ❌ `Module.A.Application` referencing `Module.B.Application`
Direct cross-references defeat the entire point of modules. Use `PublicContracts` or integration events.

### ❌ `PublicContracts` containing implementation
PublicContracts holds ONLY interfaces and DTOs. Implementation lives in the producing module's internals.

### ❌ Integration events containing internal types from the producer's Domain
The event payload is a public contract. Domain entities are internal. Define event-specific records in PublicContracts.

### ❌ Creating PublicContracts on day 1 "just in case"
Cross-module contracts exist when there is a real cross-module need. Empty placeholders rot.

### ❌ Module A reaching into Module B's database tables
Even if the schema is shared, tables belong to ONE module. Reading another module's tables directly is a boundary violation.

## Configuration, packages, analyzers

### ❌ Version wildcards in `Directory.Packages.props`
`Version="11.*"` breaks reproducibility — two developers can build different artifacts from the same code. Explicit versions only.

### ❌ Packages referenced without a version (per project)
With Central Package Management on, `<PackageReference Include="X" />` in a csproj is correct. Adding `Version="..."` in the csproj defeats centralization.

### ❌ Disabling `TreatWarningsAsErrors` locally to "ship now"
Warnings are errors. If a warning is wrong for a specific case, suppress it explicitly with `#pragma` and a comment, not by tearing down the policy.

### ❌ Adding analyzers per-project instead of in `Directory.Build.props`
Analyzers (SonarAnalyzer, Roslynator) are solution-wide. Per-project additions create drift.

### ❌ Suppressing `NuGetAudit`
If a CVE blocks the build, upgrade or replace the package. Suppressing is hiding.

### ❌ Mixing namespaces
A file at `Modules/Sales/.../Application/Orders/CreateOrder/CreateOrderCommand.cs` MUST declare `namespace {RootNamespace}.Modules.Sales.Application.Orders.CreateOrder`. Drifting namespaces break the Hard Rules and architecture tests.

## Architecture tests

### ❌ Adding a new module without updating `{RootNamespace}.ArchitectureTests`
The first commit that introduces a module also adds the test asserting its boundary. Otherwise the test value decays to zero.

### ❌ Marking a failing architecture test as `Skip`
The test catches a real violation. Either fix the code or update the test to match the new (consciously decided) rule. Skipping is hiding.

### ❌ Architecture tests that only check naming
Naming alone is brittle. Tests should assert layer dependencies, namespace conventions, internal sealed visibility, and forbidden type usage (e.g. `DbContext` cannot be referenced from `Presentation`).

## Host and runtime

### ❌ Connecting to the database as a privileged user from the Host
When the project uses split-schema permissions, `{RootNamespace}.Host` connects as the app role (no DDL grants); DDL runs through `{RootNamespace}.Migrations` as the schema owner. Mixing them risks the Host being able to alter schema in production.

### ❌ Putting connection strings or secrets in source control
Use user secrets locally, environment variables in CI/CD, a vault in production. Never commit a working credential.

### ❌ Logging the full request body or full SQL queries
Bodies and queries contain PII, tokens, secrets. Log structured events with explicit, safe fields.

### ❌ Catching exceptions in `Program.cs` to "make startup forgiving"
Startup failures must crash loudly. A silently-degraded process is worse than a stopped one.
