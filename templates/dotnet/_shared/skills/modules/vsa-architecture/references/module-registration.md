# Module Registration

Each module exposes ONE entry point to the Host through ONE `DependencyInjection.cs` file living in the module's `Infrastructure` project. The Host knows nothing about the module's internals beyond `Add{Module}Module(...)` and `Add{Module}Presentation(...)`.

## One file per module

Resist the urge to split DI registration into three files (Application, Infrastructure, Presentation). Boundaries are enforced by the csproj graph — the DI file is just registration glue. Splitting it triples the boilerplate without strengthening any boundary.

```csharp
// {RootNamespace}.Modules.Sales.Infrastructure/DependencyInjection.cs
namespace {RootNamespace}.Modules.Sales.Infrastructure;

public static class SalesModule
{
    public static IServiceCollection AddSalesModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Application layer registrations (validators, behaviors, etc.)
        services.AddValidatorsFromAssemblyContaining<Sales.Application.AssemblyReference>();

        // Infrastructure layer registrations (DbContext, repositories, options).
        services
            .AddOptions<SalesDbOptions>()
            .Bind(configuration.GetSection(SalesDbOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddDbContext<SalesDbContext>((sp, options) =>
        {
            var dbOptions = sp.GetRequiredService<IOptions<SalesDbOptions>>().Value;
            // Provider call (UseOracle / UseNpgsql / UseSqlServer) belongs to the
            // provider-specific skill. The Host stays provider-neutral.
            options.UseProvider(dbOptions.ConnectionString);
        });

        services
            .AddHealthChecks()
            .AddDbContextCheck<SalesDbContext>(
                name: "sales-db",
                tags: ["db", "ready"]);

        return services;
    }

    public static IMvcBuilder AddSalesPresentation(this IMvcBuilder mvc)
    {
        mvc.AddApplicationPart(typeof(Sales.Presentation.AssemblyReference).Assembly);
        return mvc;
    }
}
```

Two public methods because `IMvcBuilder` and `IServiceCollection` are different return types. Both live in the SAME class, in the SAME file.

## Minimal API presentation registration

When the module uses **Minimal API endpoints** instead of MVC Controllers, the `AddSalesPresentation` method takes `IServiceCollection` (not `IMvcBuilder`) and calls `RegisterApiEndpointsFromAssemblyContaining<T>()` from SharedKernel:

```csharp
// {RootNamespace}.Modules.Sales.Infrastructure/DependencyInjection.cs  (same file)
public static IServiceCollection AddSalesPresentation(this IServiceCollection services)
{
    services.RegisterApiEndpointsFromAssemblyContaining<Sales.Presentation.AssemblyReference>();
    return services;
}
```

Host wireup for Minimal APIs differs from the Controller path:

```csharp
// {RootNamespace}.Host/Program.cs
// DI phase — no .AddControllers() chain needed
builder.Services.AddSalesModule(builder.Configuration);
builder.Services.AddSalesPresentation();          // registers IApiEndpoint impls
// ...other modules...

var app = builder.Build();

// Middleware
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

// Map all registered IApiEndpoint implementations onto the versioned route group
var v1 = app.NewVersionedApi()
             .MapGroup("/api/v{version:apiVersion}")
             .HasApiVersion(new ApiVersion(1, 0));
v1.MapApiEndpoints();   // resolves all IApiEndpoint from DI and calls MapEndpoint

app.MapOpenApi();
app.Run();
```

See [endpoint-patterns-minimal](../../vsa-api/references/endpoint-patterns-minimal.md) for the `RegisterApiEndpointsFromAssemblyContaining<T>` and `MapApiEndpoints` implementations.

## When to split into multiple files

Split ONLY when ONE of these is true:

- The DI file exceeds ~200 lines and several distinct concerns live there (e.g. messaging, caching, vault adapter, EF — and they have non-trivial setup each).
- A specific concern needs its own options validation or feature flag wireup that would bloat the main file.

When splitting, group by CONCERN, not by LAYER:
- `DependencyInjection.cs` — top-level facade with `Add{Module}Module(...)`.
- `Persistence/PersistenceRegistration.cs` — DbContext + repositories + health check.
- `Messaging/MessagingRegistration.cs` — Outbox dispatcher + MassTransit consumers.

The Application layer almost never needs its own file — its registration (validators, behaviors) is two lines. Keep it in the facade.

## Host wireup

```csharp
// {RootNamespace}.Host/Program.cs
using {RootNamespace}.Modules.Sales.Infrastructure;
using {RootNamespace}.Modules.Sales.Presentation;
// ... other modules

var builder = WebApplication.CreateBuilder(args);

// Cross-cutting (added once)
builder.Services.AddControllers()
    .AddSalesPresentation();
    // .Add{Module2}Presentation()
    // .Add{Module3}Presentation();

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(/* customized — see vsa-api */);
builder.Services.AddMediator(); // source-generated; sees all referenced module assemblies

// Modules
builder.Services
    .AddSalesModule(builder.Configuration);
    // .Add{Module2}Module(builder.Configuration)
    // .Add{Module3}Module(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapOpenApi();

app.Run();
```

## AssemblyReference marker pattern

Each module has a public empty class `AssemblyReference` in `Application`, `Infrastructure`, and `Presentation` projects. Its only job is to provide a typed handle to the assembly without using fragile string-based lookups.

```csharp
// {RootNamespace}.Modules.Sales.Application/AssemblyReference.cs
namespace {RootNamespace}.Modules.Sales.Application;

public static class AssemblyReference;
```

Used for:

- FluentValidation discovery: `AddValidatorsFromAssemblyContaining<AssemblyReference>()`.
- Controller registration: `AddApplicationPart(typeof(AssemblyReference).Assembly)`.
- Architecture tests: `Types.InAssembly(typeof(AssemblyReference).Assembly)`.
- Mediator source generator hints (if needed).

## Configuration pattern: `IOptions<T>` with validation

Each module owns its own options type, registered with validation:

```csharp
// {RootNamespace}.Modules.Sales.Infrastructure/Options/SalesOptions.cs
namespace {RootNamespace}.Modules.Sales.Infrastructure.Options;

public sealed class SalesOptions
{
    public const string SectionName = "Sales";

    [Required]
    public required int MaxOpenOrdersPerCustomer { get; init; }
}
```

```csharp
// In Infrastructure DependencyInjection
services
    .AddOptions<SalesOptions>()
    .Bind(configuration.GetSection(SalesOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
```

## Anti-patterns

- ❌ Host directly calling `services.AddDbContext<...>` for a module's DbContext. That belongs to the module.
- ❌ A module's Application calling `services.AddDbContext<...>`. DbContext is Infrastructure.
- ❌ A module's Presentation calling `services.AddSomethingFromAnotherModule()`. Cross-module wireup is Host's responsibility.
- ❌ Reflection-based module discovery (`Assembly.GetTypes().Where(...)`). Use explicit `Add{Module}Module(...)` calls.
- ❌ A "ModuleBootstrapper" that knows about all modules. Host knows; modules don't know about each other.
