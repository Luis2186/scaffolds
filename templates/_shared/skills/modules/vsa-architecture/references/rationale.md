# Architecture Rationale

The decisions below are the WHY behind the Hard Rules. They are tradeoffs for a typical mid-size enterprise .NET project (10s of endpoints, single team, on-prem or managed-cloud database, no public marketplace concerns). Project-specific decisions that override these defaults live in the project's overrides (e.g. `CLAUDE.md`).

## Host type: stateless REST API

A modular monolith of this shape is designed to expose an HTTP REST API consumed by internal clients (web frontends, scripts, integration systems). Implications enforced everywhere:

- `Presentation` layer is Controllers only — no Razor, Blazor, MVC views, or server-rendered HTML.
- No session middleware, no `TempData`, no anti-forgery tokens, no `wwwroot`.
- The Host is named `{RootNamespace}.Host` (not `.WebApp`) to leave room for `{RootNamespace}.Worker` or `{RootNamespace}.Cli` deployables later without renaming.
- Each HTTP request opens and closes its own DbContext scope. State is the client's responsibility.

## Modular Monolith + Vertical Slices (chosen over Onion or pure VSA)

**Why not pure Onion / Clean Architecture?**

- For 50-100 endpoints on a moderately rich domain, the per-feature ceremony of Onion (interfaces, mappers, repository abstractions for every entity) is disproportionate.
- Provider-specific concerns (column types, JSON-as-CLOB, virtual columns, triggers) belong in `Infrastructure`. A rich Onion `Domain` mediated by repositories pushes those concerns up and adds boilerplate without value.
- Risk of "anemic domain model" is high when the domain is not complex enough to justify the layers.

**Why not pure Vertical Slices Architecture?**

- Cross-cutting concerns (audit, authorization, validation) are transversal — duplicating them in every command handler is fragile. A pipeline behavior solves this once, but it needs a place to live that VSA leaves ambiguous.
- Invariants that span aggregates (soft-delete consistency, no-self-reference, immutable history entries) must live in ONE place and be reused. Pure VSA pushes them into each slice.

**Why Modular Monolith + VSA inside (the chosen middle ground)**

- Boundaries between modules are aligned with bounded contexts. Slices inside each module keep features cohesive: `CreateOrder/`, `GetOrder/`, etc. live together, not scattered across `Controllers/`, `Services/`, `Repositories/`.
- A small but real `Domain` layer per module holds invariants without duplication.
- Transversal concerns are pipeline behaviors / decorators, registered once.
- Future-proof: if a module grows enough to deserve its own deployable, it is already isolated.

## Start with fewer modules, split when justified

Start with the smallest number of modules that fits the domain. Other potential modules live as FOLDERS inside the parent module until they earn promotion.

**Why not many modules from day one?**

- For ~10 tables and ~50-80 endpoints, five modules × four layers = 20 csproj scaffolds. Most of that scaffolding sits empty for weeks or months.
- The boundary value of a module is realized when there are real reasons to enforce it (different consistency rules, different ownership, different deployment cadence). Without those reasons, the module is ceremony.
- Splitting a folder into a module later is a mechanical refactor.

**What changes when a folder graduates to a module?**

The boundary strength jumps from "convention enforced by code review" to "compiler-enforced via csproj references". That's the only mechanical difference — the Hard Rules and Vertical Slice conventions stay identical inside.

This is YAGNI applied to architecture: build the boundary the day you have a reason for it, not the day someone might want it.

## Separate `.csproj` per module-layer (chosen over folders)

**Why not folders inside `{RootNamespace}.Host`?**

- The compiler does NOT prevent accidental cross-module references between folders. Discipline-only boundaries decay as team size grows.
- Refactoring "folder → project" later is mechanical but requires touching every consumer.

**Why separate projects**

- The compiler enforces layer rules and module boundaries. NetArchTest adds policy on top of that.
- Hard boundaries from day 1 prevent the slow drift that destroys monoliths.
- Cost is roughly 20+ `.csproj` files. Acceptable for the safety gained.

## Controllers (chosen over Minimal APIs)

- Many teams already use controllers. Aligning with existing knowledge reduces friction.
- `[ApiController]` provides automatic 400 on model state errors, parameter inference, and Problem Details integration without extra setup.
- Action filters and result filters are a mature, well-understood pipeline.
- Controllers do NOT have AOT or perf advantages over Minimal APIs, but the difference is irrelevant for typical enterprise workloads.

## EF Core code-first — chosen over SQL-first or hybrid

**Why code-first**

- A single .NET-native workflow: entities + Fluent API + `dotnet ef migrations`.
- Onboarding new developers is cheaper — no need to learn a separate migration tool.
- The schema becomes documentation in C# that travels with the code.

**Tradeoffs accepted**

- Some provider-specific features (immutable triggers, virtual columns, polymorphic checks) cannot be modeled by EF. They move to Domain-layer enforcement (entities without public setters, repository APIs without `Update`/`Delete`).
- Loss of DB-level enforcement is a real reduction in safety — a SQL session from outside the app could still violate these invariants. This is a known cost.
- Raw `migrationBuilder.Sql(...)` remains available for cases EF cannot model. It is not a smell; it is a legitimate tool used deliberately, not by default.

## Manual mapping with extension classes (chosen over AutoMapper / Mapster / Mapperly)

- Mapping is part of the contract between layers. Having it explicit in code is more readable and refactor-safe than convention-based runtime mapping.
- Extension classes co-located with the feature keep "mapping logic for X" within reach of "code that uses X".
- AutoMapper became commercial in July 2025 (Lucky Penny Software, dual license RPL-1.5 + commercial, free tier <$5M USD revenue). Mapster has not changed license but the .NET community's pragmatic post-July-2025 default migrated to **Mapperly** (source-generated, MIT, drop-in compile-time replacement).

**Why default to manual extensions over Mapperly (despite the community trend)**:
- Mapperly generates code equivalent to what manual extensions produce. The runtime result is identical.
- Manual extensions require zero new tool to learn, zero attribute decoration, zero source-generator opt-in. The team reads the mapping exactly where it is invoked.
- For moderate mapping volume (DTOs per feature slice), the marginal time saved by a generator is small compared to the cognitive cost of a third tool in the build.

**When to revisit**: if mapping volume grows large enough that hand-writing them becomes the bottleneck (rule of thumb: ~3+ minutes of every feature is mapping boilerplate), re-evaluate Mapperly. The migration cost is mechanical — Mapperly partial classes can replace the static extension classes one slice at a time.

## Central Package Management with explicit versions

- Wildcards (`Version="11.*"`) break reproducibility — two developers can build different artifacts from the same code.
- Explicit versions force conscious upgrades and play well with security scanning tools.
- Dependency updates are a separate, reviewable process (Renovate / Dependabot recommended).

## `NuGetAudit` enabled by default

- Built into the .NET SDK since .NET 8 — zero cost, immediate value.
- Fails the build on moderate-or-higher CVEs in direct dependencies.
- Indirect dependencies are scanned but warn-only (`AuditMode=direct`).

## Architecture tests from day 1

- `{RootNamespace}.ArchitectureTests` codifies the Hard Rules as executable tests.
- This is the only way to keep boundaries intact as the team grows.
- The first test should fail loudly the moment someone adds a forbidden reference, BEFORE code review.
