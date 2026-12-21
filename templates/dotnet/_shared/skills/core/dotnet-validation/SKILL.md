---
name: dotnet-validation
description: "Trigger: FluentValidation, validator, AbstractValidator, RuleFor, RuleForEach, MustAsync, ValidateOptions, IValidator, validation rules. FluentValidation 12.x + IValidateOptions patterns for .NET."
license: MIT
metadata:
  author: scaffolds
  version: "1.1"
---

## Activation Contract

- Writing a validator for a new Command or Query.
- Adding conditional, async, or cross-field rules.
- Validating `IOptions<T>` at start-up with `IValidateOptions<T>`.
- Testing a validator in isolation.
- Choosing between FluentValidation and the .NET 10 built-in validation.

## Hard Rules

- Use **FluentValidation 12.x (Apache 2.0)**. NEVER MediatR's old auto-validation. NEVER the .NET 10 built-in validation (it targets Minimal APIs + DataAnnotations; this project uses Controllers + Mediator pipeline behavior).
- Validators live INSIDE the slice that uses them: `Application/{Aggregate}/{Feature}/{Verb}{Aggregate}CommandValidator.cs`.
- Validators are `internal sealed class`. NEVER `public`.
- One Validator per Command/Query type. NEVER one class validating multiple message types.
- Inject dependencies (DbContext, etc.) via primary constructor for async/DB-aware rules. The ValidationBehavior resolves the validator from DI per request.
- The ValidationBehavior (defined in [vsa-cqrs](../vsa-cqrs/SKILL.md)) discovers validators automatically. NEVER call the validator manually from the Handler.
- `[ApiController]` auto-400 is DISABLED (`ConfigureApiBehaviorOptions.SuppressModelStateInvalidFilter = true`). Validation is the Mediator pipeline's job, not the Controller's.
- Configuration validation uses `IValidateOptions<T>` + `ValidateOnStart()`. NEVER `ValidateDataAnnotations()` alone for non-trivial options.
- Each rule MUST set both `WithErrorCode(...)` and `WithMessage(...)`. The Code is stable (machine-readable, becomes part of the Problem Details `errors` array). The Message is human-readable.
- Error codes follow the pattern `{Module}.{Aggregate}.{Property}.{Reason}`. Example: `Sales.Order.Reference.Empty`, `Sales.Order.Reference.TooLong`.
- Async rules (e.g. checking against the DB) use `MustAsync(...)` with the `CancellationToken` parameter. NEVER `Must(...)` calling `.Result` or `.Wait()` on a Task.

## Decision Gates

| Need | Action |
|---|---|
| Validate a Command's input shape (length, range, regex, required) | `RuleFor(c => c.X).NotEmpty().MaximumLength(N).Matches(...)` |
| Conditional rule (only when another property is set) | `When(...)` / `Unless(...)` — single rule or block scope → [advanced-rules](references/advanced-rules.md) |
| Two properties must agree | `RuleFor(c => c).Must(c => c.StartsAt < c.EndsAt).WithErrorCode("...")` |
| Validate a nested complex-type property | `RuleFor(c => c.Address).SetValidator(new AddressValidator())` → [advanced-rules](references/advanced-rules.md) |
| Validate a list of children | `RuleForEach(c => c.Lines).SetValidator(new OrderLineValidator())` → [advanced-rules](references/advanced-rules.md) |
| Reuse rules across validators | Extension method on `IRuleBuilder<T, TProp>` or `Include(baseValidator)` → [advanced-rules](references/advanced-rules.md) |
| Context-specific rules (create vs publish) | `RuleSet("Publish", () => { ... })` → [advanced-rules](references/advanced-rules.md) |
| Check uniqueness against DB | `MustAsync` injecting DbContext — keep in pipeline behavior, not handler → [advanced-rules](references/advanced-rules.md) |
| Complex async failure with multiple errors or state | `CustomAsync` with `context.AddFailure(...)` → [advanced-rules](references/advanced-rules.md) |
| Attach metadata to a failure (UI hints, telemetry) | `.WithState(...)` — use sparingly → [advanced-rules](references/advanced-rules.md) |
| Validate startup configuration | `IValidateOptions<MyOptions>` + `services.AddOptions<MyOptions>().ValidateOnStart()` |
| Test a validator | `new XValidator().TestValidate(command)` with FluentValidation.TestHelper |

## Execution Steps

1. Identify the message type: Command, Query, or Options.
2. Create the validator file co-located with the message: `{MessageName}Validator.cs`.
3. Declare `internal sealed class {MessageName}Validator : AbstractValidator<{MessageName}>`.
4. In the constructor, write `RuleFor(...)` chains. Always include `.WithErrorCode(code).WithMessage(message)` for every terminal rule.
5. For DB-aware rules: inject the DbContext via primary constructor; use `MustAsync(...)`; document the race window.
6. For `IOptions<T>`: write an `IValidateOptions<T>` implementation; wire `services.AddSingleton<IValidateOptions<MyOptions>, MyOptionsValidator>()` + `ValidateOnStart()` on the options registration.
7. Add tests in the matching `Tests` project using `TestValidate(...)` from `FluentValidation.TestHelper`.

## Output Contract

- One `{MessageName}Validator.cs` per Command/Query that needs validation (most do).
- Every terminal rule annotated with `WithErrorCode` + `WithMessage`.
- (For options) `{OptionsName}Validator` implementing `IValidateOptions<T>` + registration in the module's DI.
- Tests covering at least the happy path and one failing rule per validator.

## References

- [Validator patterns](references/validator-patterns.md) — sync, async, conditional, cross-field, child collections.
- [Advanced rules](references/advanced-rules.md) — nested validators, RuleForEach, MustAsync/CustomAsync, When/Unless blocks, RuleSets, reusable extensions, Include, severity, WithState.
- [Command validation specifics](references/command-validation.md) — how Validators connect to the Mediator pipeline.
- [Options validation](references/options-validation.md) — `IValidateOptions<T>` at start-up.
- [Anti-patterns](references/anti-patterns.md) — common mistakes.
