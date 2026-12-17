// Template: IValidateOptions<T> for start-up configuration validation.
// Drop into: src/Modules/{Module}/{RootNamespace}.Modules.{Module}.Infrastructure/Options/
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//   {Module}        → PascalCase module name, e.g. Sales
//
// Two files in one — split as you copy.

namespace {RootNamespace}.Modules.{Module}.Infrastructure.Options;

// =====================================================================================
// File 1 — The Options class.
// =====================================================================================

public sealed class {Module}Options
{
    public const string SectionName = "{Module}";

    public required int MaxOpenItemsPerCustomer { get; init; }
    public required string DefaultCurrency { get; init; }
    public required TimeSpan OperationTimeout { get; init; }
}

// =====================================================================================
// File 2 — The validator.
// =====================================================================================

using Microsoft.Extensions.Options;

internal sealed class {Module}OptionsValidator : IValidateOptions<{Module}Options>
{
    public ValidateOptionsResult Validate(string? name, {Module}Options options)
    {
        var failures = new List<string>();

        if (options.MaxOpenItemsPerCustomer < 1)
            failures.Add(
                $"{nameof(options.MaxOpenItemsPerCustomer)} must be >= 1 " +
                $"(was {options.MaxOpenItemsPerCustomer}).");

        if (string.IsNullOrWhiteSpace(options.DefaultCurrency))
            failures.Add($"{nameof(options.DefaultCurrency)} is required.");
        else if (options.DefaultCurrency.Length != 3)
            failures.Add(
                $"{nameof(options.DefaultCurrency)} must be an ISO 4217 3-letter code " +
                $"(was '{options.DefaultCurrency}').");

        if (options.OperationTimeout < TimeSpan.FromSeconds(1))
            failures.Add(
                $"{nameof(options.OperationTimeout)} must be >= 1 second " +
                $"(was {options.OperationTimeout}).");

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}

// =====================================================================================
// Registration in the module's DependencyInjection.cs:
// =====================================================================================
//
//   services
//       .AddOptions<{Module}Options>()
//       .Bind(configuration.GetSection({Module}Options.SectionName))
//       .ValidateOnStart();   // ← critical: fail fast at start-up
//
//   services.AddSingleton<IValidateOptions<{Module}Options>, {Module}OptionsValidator>();
