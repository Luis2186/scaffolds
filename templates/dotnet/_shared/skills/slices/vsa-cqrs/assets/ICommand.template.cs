// Template: ICommand / IQuery / Handler marker interfaces.
// Drop into: src/{RootNamespace}.SharedKernel/Application/Cqrs/
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//
// These thin wrappers over Mediator's interfaces enforce that every Handler returns
// Result<T> (martinothamar's interfaces don't enforce a return shape).

using Mediator;
using {RootNamespace}.SharedKernel.Application.Result;

namespace {RootNamespace}.SharedKernel.Application.Cqrs;

// =====================================================================================
// Marker interfaces for Commands and Queries.
// =====================================================================================

/// <summary>
/// A command that mutates state and returns no value beyond success/failure.
/// </summary>
public interface ICommand : Mediator.ICommand<Result.Result>;

/// <summary>
/// A command that mutates state and returns a value (typically the created entity's Id).
/// </summary>
public interface ICommand<TResult> : Mediator.ICommand<Result<TResult>>;

/// <summary>
/// A query that returns data. Must not mutate state.
/// </summary>
public interface IQuery<TResponse> : Mediator.IQuery<Result<TResponse>>;

// =====================================================================================
// Handler interfaces. Implement these in your slice — do NOT implement Mediator's
// interfaces directly; doing so bypasses the Result<T> contract.
// =====================================================================================

public interface ICommandHandler<TCommand>
    : Mediator.ICommandHandler<TCommand, Result.Result>
    where TCommand : ICommand;

public interface ICommandHandler<TCommand, TResult>
    : Mediator.ICommandHandler<TCommand, Result<TResult>>
    where TCommand : ICommand<TResult>;

public interface IQueryHandler<TQuery, TResponse>
    : Mediator.IQueryHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;
