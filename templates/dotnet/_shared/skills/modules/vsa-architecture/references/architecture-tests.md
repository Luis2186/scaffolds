# Architecture Tests (NetArchTest)

Enforcing layer dependencies, module boundaries, and design conventions at compile + CI time using `NetArchTest.Rules`.

## Project Setup

```xml
<!-- App.ArchitectureTests.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" />
    <PackageReference Include="AwesomeAssertions" />
    <PackageReference Include="NetArchTest.Rules" />
  </ItemGroup>
  <ItemGroup>
    <!-- Reference ALL module assemblies to test them -->
    <ProjectReference Include="..\..\src\Modules\Companies\App.Modules.Companies.Domain\*.csproj" />
    <ProjectReference Include="..\..\src\Modules\Companies\App.Modules.Companies.Application\*.csproj" />
    <ProjectReference Include="..\..\src\Modules\Companies\App.Modules.Companies.Infrastructure\*.csproj" />
    <ProjectReference Include="..\..\src\Modules\Companies\App.Modules.Companies.Presentation\*.csproj" />
    <!-- Repeat for other modules -->
  </ItemGroup>
</Project>
```

## Hard Rules

```
✅ NetArchTest.Rules (MIT license) as the library
✅ Architecture tests run in CI — they are a GATE, not optional
✅ One test class per architectural concern
✅ Tests live in App.ArchitectureTests project (solution-level, not per module)
✅ Test EVERY module boundary and layer dependency
✅ These tests PREVENT architectural erosion over time
❌ NEVER: Skip architecture tests in CI
❌ NEVER: Add [Skip] to failing architecture tests — fix the violation
```

## AssemblyReference Pattern

Each project needs a marker class so NetArchTest can locate the assembly:

```csharp
// In each project — marker class for assembly reference
namespace App.Modules.Companies.Domain;

public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
```

## Layer Dependency Tests

```csharp
public sealed class LayerDependencyTests
{
    private static readonly Assembly DomainAssembly =
        typeof(App.Modules.Companies.Domain.AssemblyReference).Assembly;
    private static readonly Assembly ApplicationAssembly =
        typeof(App.Modules.Companies.Application.AssemblyReference).Assembly;
    private static readonly Assembly InfrastructureAssembly =
        typeof(App.Modules.Companies.Infrastructure.AssemblyReference).Assembly;
    private static readonly Assembly PresentationAssembly =
        typeof(App.Modules.Companies.Presentation.AssemblyReference).Assembly;

    [Fact]
    public void Domain_ShouldNotDependOn_Application()
    {
        var result = Types
            .InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApplicationAssembly.GetName().Name)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Domain should not depend on Application. Violations: {FormatViolations(result)}");
    }

    [Fact]
    public void Domain_ShouldNotDependOn_Infrastructure()
    {
        var result = Types
            .InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn(InfrastructureAssembly.GetName().Name)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Domain_ShouldNotDependOn_Presentation()
    {
        var result = Types
            .InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn(PresentationAssembly.GetName().Name)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Application_ShouldNotDependOn_Infrastructure()
    {
        var result = Types
            .InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOn(InfrastructureAssembly.GetName().Name)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Application_ShouldNotDependOn_Presentation()
    {
        var result = Types
            .InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOn(PresentationAssembly.GetName().Name)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Presentation_ShouldNotDependOn_Infrastructure()
    {
        var result = Types
            .InAssembly(PresentationAssembly)
            .ShouldNot()
            .HaveDependencyOn(InfrastructureAssembly.GetName().Name)
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    private static string FormatViolations(TestResult result) =>
        string.Join(", ", result.FailingTypeNames ?? []);
}
```

## Module Boundary Tests

```csharp
public sealed class ModuleBoundaryTests
{
    private static readonly Assembly CompaniesAssembly =
        typeof(App.Modules.Companies.Domain.AssemblyReference).Assembly;
    private static readonly Assembly PersonnelAssembly =
        typeof(App.Modules.Personnel.Domain.AssemblyReference).Assembly;
    private static readonly Assembly DocumentsAssembly =
        typeof(App.Modules.Documents.Domain.AssemblyReference).Assembly;

    [Fact]
    public void Companies_ShouldNotDependOn_Personnel()
    {
        var result = Types
            .InAssembly(CompaniesAssembly)
            .ShouldNot()
            .HaveDependencyOn(PersonnelAssembly.GetName().Name)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "Companies module must not reference Personnel module internals");
    }

    [Fact]
    public void Companies_ShouldNotDependOn_Documents()
    {
        var result = Types
            .InAssembly(CompaniesAssembly)
            .ShouldNot()
            .HaveDependencyOn(DocumentsAssembly.GetName().Name)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "Companies module must not reference Documents module internals");
    }

    [Fact]
    public void Personnel_ShouldNotDependOn_Companies()
    {
        var result = Types
            .InAssembly(PersonnelAssembly)
            .ShouldNot()
            .HaveDependencyOn(CompaniesAssembly.GetName().Name)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "Personnel module must not reference Companies module internals");
    }
}
```

## Cross-Module Access via PublicApi Only

Modules may communicate across boundaries ONLY through a dedicated `PublicApi` assembly (contracts, events, public interfaces). Direct dependency on another module's Domain, Application, Infrastructure, or Presentation internals is forbidden.

```csharp
public sealed class CrossModulePublicApiTests
{
    // The module under test
    private static readonly Assembly CompaniesApplicationAssembly =
        typeof(App.Modules.Companies.Application.AssemblyReference).Assembly;

    // The internal assemblies of the OTHER module that must NOT be referenced
    private static readonly string[] PersonnelInternalAssemblies =
    [
        typeof(App.Modules.Personnel.Domain.AssemblyReference).Assembly.GetName().Name!,
        typeof(App.Modules.Personnel.Application.AssemblyReference).Assembly.GetName().Name!,
        typeof(App.Modules.Personnel.Infrastructure.AssemblyReference).Assembly.GetName().Name!,
        typeof(App.Modules.Personnel.Presentation.AssemblyReference).Assembly.GetName().Name!,
    ];

    [Fact]
    public void Companies_ShouldNotDependOnPersonnel_Internals()
    {
        // Only App.Modules.Personnel.PublicApi is allowed as a cross-module dependency.
        // Any dependency on Domain/Application/Infrastructure/Presentation of Personnel is a violation.
        var result = Types
            .InAssembly(CompaniesApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(PersonnelInternalAssemblies)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Companies may only access Personnel through its PublicApi assembly. " +
            $"Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
```

Repeat this pattern for every module pair that has a cross-module relationship.

## Design Convention Tests

### Domain Events Must Be Sealed

```csharp
[Fact]
public void DomainEvents_ShouldBe_Sealed()
{
    var result = Types
        .InAssembly(DomainAssembly)
        .That()
        .ImplementInterface(typeof(IDomainEvent))
        .Should()
        .BeSealed()
        .GetResult();

    result.IsSuccessful.Should().BeTrue(
        $"All domain events must be sealed. Violations: {FormatViolations(result)}");
}
```

### Entities Must Have Private Constructors

```csharp
[Fact]
public void Entities_ShouldHave_PrivateConstructors()
{
    var entityTypes = Types
        .InAssembly(DomainAssembly)
        .That()
        .Inherit(typeof(Entity))
        .GetTypes();

    foreach (var entityType in entityTypes)
    {
        var constructors = entityType.GetConstructors(
            BindingFlags.Public | BindingFlags.Instance);

        constructors.Should().BeEmpty(
            $"Entity {entityType.Name} should not have public constructors. " +
            "Use static factory methods instead.");
    }
}
```

### Handlers Must Follow Naming Convention

```csharp
[Fact]
public void CommandHandlers_ShouldEndWith_CommandHandler()
{
    var result = Types
        .InAssembly(ApplicationAssembly)
        .That()
        .ImplementInterface(typeof(ICommandHandler<,>))
        .Should()
        .HaveNameEndingWith("CommandHandler")
        .GetResult();

    result.IsSuccessful.Should().BeTrue(
        $"All command handlers must end with 'CommandHandler'. " +
        $"Violations: {FormatViolations(result)}");
}

[Fact]
public void QueryHandlers_ShouldEndWith_QueryHandler()
{
    var result = Types
        .InAssembly(ApplicationAssembly)
        .That()
        .ImplementInterface(typeof(IQueryHandler<,>))
        .Should()
        .HaveNameEndingWith("QueryHandler")
        .GetResult();

    result.IsSuccessful.Should().BeTrue();
}
```

### Handlers Must Be Internal and Sealed

```csharp
[Fact]
public void Handlers_ShouldBe_InternalAndSealed()
{
    var handlerTypes = Types
        .InAssembly(ApplicationAssembly)
        .That()
        .ImplementInterface(typeof(ICommandHandler<,>))
        .Or()
        .ImplementInterface(typeof(ICommandHandler<>))
        .Or()
        .ImplementInterface(typeof(IQueryHandler<,>))
        .GetTypes();

    foreach (var handlerType in handlerTypes)
    {
        handlerType.IsSealed.Should().BeTrue(
            $"Handler {handlerType.Name} must be sealed");
        handlerType.IsNotPublic.Should().BeTrue(
            $"Handler {handlerType.Name} must be internal (not public)");
    }
}
```

### Validators Must Follow Naming Convention

```csharp
[Fact]
public void Validators_ShouldEndWith_Validator()
{
    var result = Types
        .InAssembly(ApplicationAssembly)
        .That()
        .Inherit(typeof(AbstractValidator<>))
        .Should()
        .HaveNameEndingWith("Validator")
        .GetResult();

    result.IsSuccessful.Should().BeTrue();
}
```

## Domain Must Have Zero External Dependencies

```csharp
[Fact]
public void Domain_ShouldNotDependOn_ExternalPackages()
{
    var forbiddenDependencies = new[]
    {
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "Dapper",
        "FluentValidation",
        "MassTransit",
        "Serilog",
        "Newtonsoft.Json"
    };

    foreach (var dependency in forbiddenDependencies)
    {
        var result = Types
            .InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn(dependency)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Domain must not depend on {dependency}");
    }
}
```

## CI Integration

```yaml
# In GitHub Actions workflow
- name: Run Architecture Tests
  run: dotnet test tests/App.ArchitectureTests --no-build --verbosity normal
  # This MUST pass — architecture tests are a gate
```

## Decision Tree

```
New module added?               → Add module boundary tests
New layer in module?            → Add layer dependency tests
New design convention?          → Add convention enforcement test
Cross-module relationship?      → Add PublicApi-only test
Architectural rule violated?    → Fix the code, NEVER skip the test
```

## Anti-Patterns

```
❌ Skipping architecture tests with [Skip] or [Fact(Skip = "...")]
❌ Not running architecture tests in CI
❌ Testing only layer dependencies but not module boundaries
❌ Not testing naming conventions (handlers, validators, events)
❌ Having architecture tests per module instead of centralized
❌ Not adding AssemblyReference marker classes
❌ Referencing another module's internals directly instead of going through PublicApi
```
