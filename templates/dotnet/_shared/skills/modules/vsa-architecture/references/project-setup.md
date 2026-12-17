# Project Setup

Six-step process to bootstrap a new modular monolith .NET solution from zero. Replace `{RootNamespace}` (e.g. `MyApp`) and `{Module}` (e.g. `Sales`) with your project's names. Execute in order.

## 1. Create solution and host

```powershell
# From repo root
dotnet new sln -n {RootNamespace}

# SharedKernel
dotnet new classlib -n {RootNamespace}.SharedKernel -o src/{RootNamespace}.SharedKernel
dotnet sln add src/{RootNamespace}.SharedKernel/{RootNamespace}.SharedKernel.csproj

# Host (Web API)
dotnet new webapi -n {RootNamespace}.Host -o src/{RootNamespace}.Host --use-controllers
dotnet sln add src/{RootNamespace}.Host/{RootNamespace}.Host.csproj
dotnet add src/{RootNamespace}.Host/{RootNamespace}.Host.csproj reference src/{RootNamespace}.SharedKernel/{RootNamespace}.SharedKernel.csproj

# Migrations runner
dotnet new console -n {RootNamespace}.Migrations -o src/{RootNamespace}.Migrations
dotnet sln add src/{RootNamespace}.Migrations/{RootNamespace}.Migrations.csproj
```

Delete the template artifacts from `{RootNamespace}.Host`: `WeatherForecast.cs`, `Controllers/WeatherForecastController.cs`, `{RootNamespace}.Host.http`.

## 2. Place root configuration files

Copy the templates from `assets/` into the repo root:

- `assets/Directory.Build.props` → `Directory.Build.props`
- `assets/Directory.Packages.props` → `Directory.Packages.props`
- `assets/editorconfig` → `.editorconfig`
- `assets/docker-compose.yml` → `docker-compose.yml`

After placement, run `dotnet restore` to apply Central Package Management and the analyzer.

## 3. Architecture tests project

```powershell
dotnet new xunit -n {RootNamespace}.ArchitectureTests -o tests/{RootNamespace}.ArchitectureTests
dotnet sln add tests/{RootNamespace}.ArchitectureTests/{RootNamespace}.ArchitectureTests.csproj

# Reference all modules + SharedKernel (added as modules appear)
dotnet add tests/{RootNamespace}.ArchitectureTests/{RootNamespace}.ArchitectureTests.csproj package NetArchTest.Rules
```

The first test enforces the Hard Rules from `SKILL.md`. See the `vsa-architecture` skill (when available) for the test catalog.

## 4. First module

```powershell
$MODULE = "{Module}"           # e.g. "Sales"
$ROOT_NS = "{RootNamespace}"   # e.g. "MyApp"
$ROOT = "src/Modules/$MODULE"

dotnet new classlib -n "$ROOT_NS.Modules.$MODULE.Domain"         -o "$ROOT/$ROOT_NS.Modules.$MODULE.Domain"
dotnet new classlib -n "$ROOT_NS.Modules.$MODULE.Application"    -o "$ROOT/$ROOT_NS.Modules.$MODULE.Application"
dotnet new classlib -n "$ROOT_NS.Modules.$MODULE.Infrastructure" -o "$ROOT/$ROOT_NS.Modules.$MODULE.Infrastructure"
dotnet new classlib -n "$ROOT_NS.Modules.$MODULE.Presentation"   -o "$ROOT/$ROOT_NS.Modules.$MODULE.Presentation"

# Add all to sln
Get-ChildItem "$ROOT" -Recurse -Filter "*.csproj" | ForEach-Object { dotnet sln add $_.FullName }

# Wire references per Hard Rules
dotnet add "$ROOT/$ROOT_NS.Modules.$MODULE.Domain/$ROOT_NS.Modules.$MODULE.Domain.csproj"               reference "src/$ROOT_NS.SharedKernel/$ROOT_NS.SharedKernel.csproj"
dotnet add "$ROOT/$ROOT_NS.Modules.$MODULE.Application/$ROOT_NS.Modules.$MODULE.Application.csproj"     reference "$ROOT/$ROOT_NS.Modules.$MODULE.Domain/$ROOT_NS.Modules.$MODULE.Domain.csproj"
dotnet add "$ROOT/$ROOT_NS.Modules.$MODULE.Application/$ROOT_NS.Modules.$MODULE.Application.csproj"     reference "src/$ROOT_NS.SharedKernel/$ROOT_NS.SharedKernel.csproj"
dotnet add "$ROOT/$ROOT_NS.Modules.$MODULE.Infrastructure/$ROOT_NS.Modules.$MODULE.Infrastructure.csproj" reference "$ROOT/$ROOT_NS.Modules.$MODULE.Application/$ROOT_NS.Modules.$MODULE.Application.csproj"
dotnet add "$ROOT/$ROOT_NS.Modules.$MODULE.Infrastructure/$ROOT_NS.Modules.$MODULE.Infrastructure.csproj" reference "$ROOT/$ROOT_NS.Modules.$MODULE.Domain/$ROOT_NS.Modules.$MODULE.Domain.csproj"
dotnet add "$ROOT/$ROOT_NS.Modules.$MODULE.Infrastructure/$ROOT_NS.Modules.$MODULE.Infrastructure.csproj" reference "src/$ROOT_NS.SharedKernel/$ROOT_NS.SharedKernel.csproj"
dotnet add "$ROOT/$ROOT_NS.Modules.$MODULE.Presentation/$ROOT_NS.Modules.$MODULE.Presentation.csproj"   reference "$ROOT/$ROOT_NS.Modules.$MODULE.Application/$ROOT_NS.Modules.$MODULE.Application.csproj"
dotnet add "$ROOT/$ROOT_NS.Modules.$MODULE.Presentation/$ROOT_NS.Modules.$MODULE.Presentation.csproj"   reference "src/$ROOT_NS.SharedKernel/$ROOT_NS.SharedKernel.csproj"

# Host references Presentation + Infrastructure (for DI wireup ONLY)
dotnet add "src/$ROOT_NS.Host/$ROOT_NS.Host.csproj" reference "$ROOT/$ROOT_NS.Modules.$MODULE.Presentation/$ROOT_NS.Modules.$MODULE.Presentation.csproj"
dotnet add "src/$ROOT_NS.Host/$ROOT_NS.Host.csproj" reference "$ROOT/$ROOT_NS.Modules.$MODULE.Infrastructure/$ROOT_NS.Modules.$MODULE.Infrastructure.csproj"

# Migrations references Infrastructure (for the DbContext)
dotnet add "src/$ROOT_NS.Migrations/$ROOT_NS.Migrations.csproj" reference "$ROOT/$ROOT_NS.Modules.$MODULE.Infrastructure/$ROOT_NS.Modules.$MODULE.Infrastructure.csproj"
```

After every module: rebuild `{RootNamespace}.ArchitectureTests` to confirm boundaries.

## 5. Start the database locally

```powershell
docker compose up -d db
```

The compose file shipped with `assets/docker-compose.yml` ships a single database service. First boot may take a few minutes depending on the image. Verify the container is healthy before running migrations.

If the project uses split-schema permissions (a schema owner that runs DDL, an app role that runs DML), create both roles as part of the bootstrap. The exact SQL is provider-specific and lives in the database skill the project uses (e.g. `dotnet-oracle` for Oracle, `dotnet-postgres` for PostgreSQL). The general shape is:

- `{schema_owner}` — DDL grants. Used by `{RootNamespace}.Migrations`.
- `{app_role}` — DML grants only (no DDL). Used by `{RootNamespace}.Host`.

`{RootNamespace}.Host` connects as `{app_role}`. `{RootNamespace}.Migrations` connects as `{schema_owner}`.

## 6. Run

```powershell
# Apply migrations (as schema owner)
dotnet run --project src/{RootNamespace}.Migrations

# Start API (as app role)
dotnet run --project src/{RootNamespace}.Host
```

Verify health: `curl http://localhost:5000/health/ready` (assuming health endpoint registered).
