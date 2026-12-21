# Options Validation

How to validate `IOptions<T>` (configuration objects) at start-up. Different mechanism from Command validation but the same library.

## The two layers of options validation

| Layer | What it catches | Mechanism |
|---|---|---|
| `[Required]`, `[Range]`, etc. | Trivial shape: required keys, ranges. | `services.AddOptions<T>().ValidateDataAnnotations()` |
| `IValidateOptions<T>` | Cross-field, business invariants, complex format checks. | `services.AddSingleton<IValidateOptions<T>, MyValidator>()` |

In this project, use `IValidateOptions<T>` whenever the options have ANY non-trivial rule. DataAnnotations is fine as a complement for simple required/range checks.

## Why validate at start-up

If `appsettings.json` is missing a required value, you want the app to FAIL TO START — loudly. NOT to start "fine" and crash on the first request that touches the option.

`ValidateOnStart()` guarantees the validation runs eagerly when the host starts, not lazily on first access.

## The pattern

### 1. Define the options class

```csharp
// Infrastructure/Options/SalesOptions.cs
namespace MyApp.Modules.Sales.Infrastructure.Options;

public sealed class SalesOptions
{
    public const string SectionName = "Sales";

    public required int MaxOpenOrdersPerCustomer { get; init; }
    public required string DefaultCurrency { get; init; } = "USD";
    public required TimeSpan ConfirmationTimeout { get; init; }
}
```

### 2. Write the validator

```csharp
// Infrastructure/Options/SalesOptionsValidator.cs
using Microsoft.Extensions.Options;

namespace MyApp.Modules.Sales.Infrastructure.Options;

internal sealed class SalesOptionsValidator : IValidateOptions<SalesOptions>
{
    public ValidateOptionsResult Validate(string? name, SalesOptions options)
    {
        var failures = new List<string>();

        if (options.MaxOpenOrdersPerCustomer < 1)
            failures.Add($"MaxOpenOrdersPerCustomer must be ≥ 1 (was {options.MaxOpenOrdersPerCustomer}).");

        if (string.IsNullOrWhiteSpace(options.DefaultCurrency))
            failures.Add("DefaultCurrency is required.");
        else if (options.DefaultCurrency.Length != 3)
            failures.Add($"DefaultCurrency must be an ISO 4217 3-letter code (was '{options.DefaultCurrency}').");

        if (options.ConfirmationTimeout < TimeSpan.FromMinutes(1))
            failures.Add($"ConfirmationTimeout must be ≥ 1 minute (was {options.ConfirmationTimeout}).");

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
```

### 3. Register it in the module's DI

```csharp
// Module DI extension
services
    .AddOptions<SalesOptions>()
    .Bind(configuration.GetSection(SalesOptions.SectionName))
    .ValidateOnStart();

services.AddSingleton<IValidateOptions<SalesOptions>, SalesOptionsValidator>();
```

The `ValidateOnStart()` is what makes the host crash IF the validation fails. Without it, validation runs lazily on the first injection of `IOptions<SalesOptions>`.

## Variant: FluentValidation for `IValidateOptions<T>`

You can reuse the same FluentValidation skill set:

```csharp
internal sealed class SalesOptionsFluentValidator
    : AbstractValidator<SalesOptions>, IValidateOptions<SalesOptions>
{
    public SalesOptionsFluentValidator()
    {
        RuleFor(o => o.MaxOpenOrdersPerCustomer).GreaterThanOrEqualTo(1);
        RuleFor(o => o.DefaultCurrency).NotEmpty().Length(3);
        RuleFor(o => o.ConfirmationTimeout).GreaterThanOrEqualTo(TimeSpan.FromMinutes(1));
    }

    public ValidateOptionsResult Validate(string? name, SalesOptions options)
    {
        var result = Validate(options);
        return result.IsValid
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(result.Errors.Select(e => e.ErrorMessage));
    }
}
```

Pros: consistent rule syntax across Commands and Options.
Cons: pulls FluentValidation into Infrastructure projects that might not otherwise need it.

In this project, use plain `IValidateOptions<T>` for options (no FluentValidation dependency in Infrastructure) and reserve FluentValidation for Application-layer Commands.

## Multiple options classes

A module may have several:

- `SalesOracleOptions` (connection string).
- `SalesOptions` (business policy).
- `SalesNotificationOptions` (email templates).

Each gets its own class, its own section in `appsettings.json`, and its own validator. Don't lump them into one giant `SalesOptions` — start-up errors become cryptic.

## Connection strings

Connection strings have their own section convention (`Oracle:Catalog:ConnectionString`) and their own validator. See [dotnet-oracle/references/provider-setup.md](../../dotnet-oracle/references/provider-setup.md).

The validator for connection strings typically:

- Checks the string is non-empty.
- Checks it parses (provider-specific — e.g. `OracleConnectionStringBuilder`).
- Optionally checks the host is reachable (start-up health check, not validator).

## Testing start-up validation

Two ways:

1. **Unit test the validator**: pass invalid options to `Validate(null, options)`, assert it returns `Fail` with the expected messages.
2. **Integration test the host**: spin up `WebApplicationFactory` with broken config, assert it throws on `host.Start()`.

The unit test is faster. The integration test is the safety net — it catches "I forgot to call ValidateOnStart".

## When start-up validation is NOT enough

Some configs become invalid AT RUNTIME (e.g. a feature flag flipping in a remote config service). For those, write a defensive check in the Handler that uses the option:

```csharp
internal sealed class CreateOrderCommandHandler(
    IOptionsSnapshot<SalesOptions> options, ...)
    : ICommandHandler<CreateOrderCommand, Guid>
{
    public async ValueTask<Result<Guid>> Handle(...)
    {
        var opt = options.Value;
        if (opt.MaxOpenOrdersPerCustomer < 1)
            return SalesErrors.MisconfiguredMaxOrders();

        // ... rest
    }
}
```

Rare. For most options, start-up validation is enough.

## `IOptions<T>` vs `IOptionsSnapshot<T>` vs `IOptionsMonitor<T>`

- `IOptions<T>` — singleton snapshot. Captured at app start. Use for stable configuration.
- `IOptionsSnapshot<T>` — recomputed per scope (per HTTP request). Use if the option may change between requests.
- `IOptionsMonitor<T>` — fires events when the config file changes. Use for long-running services that must react to changes.

For Handlers, `IOptions<T>` is almost always right. The other two are for advanced scenarios.
