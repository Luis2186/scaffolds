// Template: Mediator + pipeline behavior registration in the Host.
// Drop into: src/{RootNamespace}.Host/Extensions/MediatorRegistrationExtensions.cs
// (or inline in Program.cs)
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//
// Order of pipeline behaviors matters: first in the array = OUTERMOST.
// Use array ASSIGNMENT — canonical API per martinothamar/Mediator README.
//
// ISender NOTE: martinothamar/Mediator v3 exports ISender directly.
// AddMediator() registers ISender, IMediator, and IPublisher automatically.
// DO NOT add a custom ISender registration — it is not needed.

using FluentValidation;
using {RootNamespace}.SharedKernel.Application.Behaviors;

namespace {RootNamespace}.Host.Extensions;

public static class MediatorRegistrationExtensions
{
    public static IServiceCollection AddMediatorAndBehaviors(this IServiceCollection services)
    {
        // 1. Mediator core. The source generator wires up dispatchers at build time.
        //    AddMediator() also registers Mediator.ISender, Mediator.IMediator, and
        //    Mediator.IPublisher in DI — inject ISender in controllers/endpoints.
        services.AddMediator(options =>
        {
            options.ServiceLifetime = ServiceLifetime.Scoped;

            // Behaviors run outermost-first (first in array = outermost).
            // LoggingBehavior sees EVERYTHING, including failures from validation.
            // Use array ASSIGNMENT, not .Add() — this is the canonical martinothamar API.
            options.PipelineBehaviors =
            [
                typeof(LoggingBehavior<,>),      // outermost
                typeof(ValidationBehavior<,>),   // short-circuits if input is invalid
                // typeof(AuditBehavior<,>),     // optional — see vsa-cqrs/references/pipeline-behaviors.md
                // typeof(TransactionBehavior<,>), // optional — only for Commands needing multi-step atomicity
            ];
        });

        // 2. FluentValidation — discover validators from every module's Application assembly.
        // Each module exposes an AssemblyReference marker class for this.
        services.AddValidatorsFromAssemblyContaining<
            {RootNamespace}.Modules.{Module}.Application.AssemblyReference>();
        // Repeat the line per module:
        //   .AddValidatorsFromAssemblyContaining<MyApp.Modules.Inventory.Application.AssemblyReference>();

        return services;
    }
}
