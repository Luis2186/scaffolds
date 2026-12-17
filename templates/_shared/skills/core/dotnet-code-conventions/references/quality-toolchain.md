# Quality Toolchain

Project-wide settings that enforce code quality at build time. These are infrastructure decisions, not per-developer preferences — configure them once in version-controlled files and let the toolchain enforce them.

## Directory.Build.props — solution-wide properties

Place `Directory.Build.props` next to the `.sln` file. Every `.csproj` in the solution inherits it automatically.

```xml
<Project>
  <PropertyGroup>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <AnalysisLevel>latest</AnalysisLevel>
    <AnalysisMode>All</AnalysisMode>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <CodeAnalysisTreatWarningsAsErrors>true</CodeAnalysisTreatWarningsAsErrors>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Meziantou.Analyzer" Version="2.0.155">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="SonarAnalyzer.CSharp" Version="9.26.0.92422">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="Roslynator.Analyzers" Version="4.12.4">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
  </ItemGroup>
</Project>
```

Key properties explained:

| Property | Effect |
|---|---|
| `LangVersion=latest` | Always use the current C# version for the target SDK. |
| `Nullable=enable` | Nullable reference types ON. Compiler enforces null annotations solution-wide. |
| `AnalysisLevel=latest` | Most recent ruleset; picks up improvements automatically on SDK updates. |
| `AnalysisMode=All` | Enables the full set of built-in Roslyn analyzers. |
| `TreatWarningsAsErrors=true` | Zero warnings policy — code that warns does not compile. |
| `CodeAnalysisTreatWarningsAsErrors=true` | Same for analyzer diagnostics. |
| `EnforceCodeStyleInBuild=true` | Style rules from `.editorconfig` become build errors, not just IDE hints. |

Analyzer packages use `PrivateAssets=all` so they are development-only and are NOT deployed with the published application — zero runtime overhead.

## Central Package Management — Directory.Packages.props

Centralise NuGet version pins so no `.csproj` can accidentally use a mismatched version.

```xml
<!-- Directory.Packages.props — next to Directory.Build.props -->
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>

  <ItemGroup>
    <!-- Declare versions here; no Version= in individual csproj files -->
    <PackageVersion Include="Meziantou.Analyzer" Version="2.0.155" />
    <PackageVersion Include="SonarAnalyzer.CSharp" Version="9.26.0.92422" />
    <PackageVersion Include="Roslynator.Analyzers" Version="4.12.4" />
    <!-- ... other packages -->
  </ItemGroup>
</Project>
```

Individual `.csproj` files reference the package without a version:

```xml
<ItemGroup>
  <PackageReference Include="Meziantou.Analyzer">
    <PrivateAssets>all</PrivateAssets>
    <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
  </PackageReference>
</ItemGroup>
```

Benefits: version conflicts are impossible; upgrades happen in one file; CI can audit a single location.

## Analyzers in use

| Package | What it catches |
|---|---|
| `Meziantou.Analyzer` | Async correctness, string formatting, security patterns, API usage correctness. |
| `SonarAnalyzer.CSharp` | Code smells, security vulnerabilities, OWASP-aligned checks. |
| `Roslynator.Analyzers` | Style, redundant code, refactoring suggestions. |

These run at build time — not just in the IDE. A CI pipeline that builds the project enforces every rule without extra steps.

## .editorconfig — severity overrides and style rules

`.editorconfig` lives next to the `.sln` file and controls both IDE behaviour and build-time enforcement (via `EnforceCodeStyleInBuild`).

Representative rules:

```ini
root = true

[*.{cs,vb}]
# Organize usings
dotnet_sort_system_directives_first = true
dotnet_separate_import_directive_groups = false

# Disallow this. qualification
dotnet_style_qualification_for_field = false:error
dotnet_style_qualification_for_property = false:error
dotnet_style_qualification_for_method = false:error
dotnet_style_qualification_for_event = false:error

# Language keywords over BCL type names
dotnet_style_predefined_type_for_locals_parameters_members = true:error
dotnet_style_predefined_type_for_member_access = true:error

# var preferences
csharp_style_var_when_type_is_apparent = true:warning
csharp_style_var_for_built_in_types = false:warning

# Braces always
csharp_prefer_braces = true:error

# Async/await — forward CancellationToken
dotnet_diagnostic.CA2016.severity = error

# Suppress ConfigureAwait(false) noise in ASP.NET Core
dotnet_diagnostic.CA2007.severity = none
```

The `.editorconfig` file is the single place to tune rule severities. A suppressed rule (`none`) is explicit; an undocumented suppression is a code smell.

## What zero-warnings means in practice

`TreatWarningsAsErrors` makes warnings compile errors. The team's goal is always a clean build. When adding a new analyzer package, temporarily set `TreatWarningsAsErrors=false`, fix all new violations, then re-enable. Never leave warnings suppressed without a `#pragma warning disable` comment that names the exact rule and the reason.

```csharp
// Acceptable — explicit, named suppression with reason
#pragma warning disable CA1031 // Catch general Exception: intentional top-level catch in hosted service startup
catch (Exception ex)
{
    logger.LogCritical(ex, "Startup failed.");
    throw;
}
#pragma warning restore CA1031
```
