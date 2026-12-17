// Template: FluentValidation validator for a Command. Includes sync and async rules.
// Drop into: src/Modules/{Module}/{RootNamespace}.Modules.{Module}.Application/{Aggregate}/{Feature}/{Verb}{Aggregate}CommandValidator.cs
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//   {Module}        → PascalCase module name, e.g. Sales
//   {Aggregate}     → PascalCase aggregate name (singular), e.g. Order
//   {Verb}          → action verb, e.g. Create, Update, Cancel
//
// The ValidationBehavior (in vsa-cqrs/assets/ValidationBehavior.template.cs) auto-discovers
// this validator from DI. Do NOT call it manually from the Controller or the Handler.

using FluentValidation;
using Microsoft.EntityFrameworkCore;
using {RootNamespace}.Modules.{Module}.Domain.{Aggregate}s;
using {RootNamespace}.Modules.{Module}.Infrastructure.Persistence;

namespace {RootNamespace}.Modules.{Module}.Application.{Aggregate}s.{Verb}{Aggregate};

internal sealed class {Verb}{Aggregate}CommandValidator
    : AbstractValidator<{Verb}{Aggregate}Command>
{
    // Primary constructor — inject DbContext (or any module service) for async rules.
    public {Verb}{Aggregate}CommandValidator({Module}DbContext db)
    {
        // -------------------------------------------------------------------
        // Shape rules — synchronous, fast.
        // -------------------------------------------------------------------

        RuleFor(c => c.CustomerId)
            .NotEmpty()
                .WithErrorCode("{Module}.{Aggregate}.CustomerId.Empty")
                .WithMessage("CustomerId is required.");

        RuleFor(c => c.Reference)
            .NotEmpty()
                .WithErrorCode("{Module}.{Aggregate}.Reference.Empty")
                .WithMessage("Reference is required.")
            .MaximumLength(200)
                .WithErrorCode("{Module}.{Aggregate}.Reference.TooLong")
                .WithMessage("Reference cannot exceed 200 characters.")
            .Matches(@"^[A-Z0-9\-]+$")
                .WithErrorCode("{Module}.{Aggregate}.Reference.InvalidFormat")
                .WithMessage("Reference must contain only uppercase letters, digits, and dashes.");

        RuleFor(c => c.Notes)
            .MaximumLength(1000)
                .WithErrorCode("{Module}.{Aggregate}.Notes.TooLong")
                .WithMessage("Notes cannot exceed 1000 characters.")
            .When(c => c.Notes is not null);

        // -------------------------------------------------------------------
        // Async rules — only after shape rules pass, so DB queries are cheap.
        // RuleFor + DependentRules ensures shape failures short-circuit the async work.
        // -------------------------------------------------------------------

        RuleFor(c => c.CustomerId)
            .DependentRules(() =>
            {
                RuleFor(c => c.CustomerId)
                    .MustAsync(async (customerId, ct) =>
                        await db.Customers.AnyAsync(
                            cu => cu.Id == CustomerId.From(customerId), ct))
                    .WithErrorCode("{Module}.{Aggregate}.CustomerId.NotFound")
                    .WithMessage("The specified customer does not exist.");
            });

        // Best-effort uniqueness check. The DB unique index is the authoritative defense
        // against races; this check exists for UX — a fast 400 instead of a 409 after save.
        RuleFor(c => c)
            .MustAsync(async (cmd, ct) =>
                !await db.{Aggregate}s.AnyAsync(o =>
                    o.CustomerId == CustomerId.From(cmd.CustomerId) &&
                    o.Reference == cmd.Reference, ct))
            .WithErrorCode("{Module}.{Aggregate}.Reference.AlreadyTaken")
            .WithMessage("Reference is already used for this customer.");
    }
}
