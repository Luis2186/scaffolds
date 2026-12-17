// =============================================================================
// DECORATOR PATTERN — Cross-cutting concerns via Scrutor
// =============================================================================
// Use when: Adding logging, caching, validation, retry to existing services
// without modifying the original implementation.
// Key: Same interface, wrapping the original. Registered with Scrutor.
// =============================================================================

// --- 1. CQRS Handler Decorators (Generic, applied to ALL handlers) ---

// Logging Decorator
internal sealed class LoggingCommandHandlerDecorator<TCommand>
    : ICommandHandler<TCommand> where TCommand : ICommand
{
    private readonly ICommandHandler<TCommand> _inner;
    private readonly ILogger<LoggingCommandHandlerDecorator<TCommand>> _logger;

    public LoggingCommandHandlerDecorator(
        ICommandHandler<TCommand> inner,
        ILogger<LoggingCommandHandlerDecorator<TCommand>> logger)
    {
        _inner = inner;
        _logger = logger;
    }

    public async Task<Result> Handle(TCommand command, CancellationToken ct)
    {
        var commandName = typeof(TCommand).Name;

        _logger.LogInformation("Handling command {CommandName} {@Command}",
            commandName, command);

        var stopwatch = Stopwatch.StartNew();

        try
        {
            var result = await _inner.Handle(command, ct);
            stopwatch.Stop();

            if (result.IsSuccess)
            {
                _logger.LogInformation(
                    "Completed {CommandName} in {ElapsedMs}ms",
                    commandName, stopwatch.ElapsedMilliseconds);
            }
            else
            {
                _logger.LogWarning(
                    "Failed {CommandName} in {ElapsedMs}ms — Error: {Error}",
                    commandName, stopwatch.ElapsedMilliseconds, result.Error);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex,
                "Unhandled exception in {CommandName} after {ElapsedMs}ms",
                commandName, stopwatch.ElapsedMilliseconds);
            throw;
        }
    }
}

// Validation Decorator
internal sealed class ValidationCommandHandlerDecorator<TCommand>
    : ICommandHandler<TCommand> where TCommand : ICommand
{
    private readonly ICommandHandler<TCommand> _inner;
    private readonly IEnumerable<IValidator<TCommand>> _validators;

    public ValidationCommandHandlerDecorator(
        ICommandHandler<TCommand> inner,
        IEnumerable<IValidator<TCommand>> validators)
    {
        _inner = inner;
        _validators = validators;
    }

    public async Task<Result> Handle(TCommand command, CancellationToken ct)
    {
        if (!_validators.Any())
            return await _inner.Handle(command, ct);

        var context = new ValidationContext<TCommand>(command);

        var failures = _validators
            .Select(v => v.Validate(context))
            .SelectMany(result => result.Errors)
            .Where(failure => failure is not null)
            .Select(failure => new Error(failure.PropertyName, failure.ErrorMessage))
            .Distinct()
            .ToArray();

        if (failures.Length != 0)
            return Result.Failure(new ValidationError(failures));

        return await _inner.Handle(command, ct);
    }
}

// Caching Decorator for Queries
internal sealed class CachingQueryHandlerDecorator<TQuery, TResponse>
    : IQueryHandler<TQuery, TResponse>
    where TQuery : ICachedQuery<TResponse>  // Only applies to cached queries
{
    private readonly IQueryHandler<TQuery, TResponse> _inner;
    private readonly IFusionCache _cache;

    public CachingQueryHandlerDecorator(
        IQueryHandler<TQuery, TResponse> inner,
        IFusionCache cache)
    {
        _inner = inner;
        _cache = cache;
    }

    public async Task<Result<TResponse>> Handle(TQuery query, CancellationToken ct)
    {
        return await _cache.GetOrSetAsync(
            query.CacheKey,
            async (ctx, ct2) => await _inner.Handle(query, ct2),
            new FusionCacheEntryOptions(query.Expiration),
            ct);
    }
}

// --- 2. Repository Decorator (specific service) ---

internal sealed class CachingEmpresaRepository : IEmpresaRepository
{
    private readonly IEmpresaRepository _inner;
    private readonly IFusionCache _cache;
    private const string Prefix = "empresa";

    public CachingEmpresaRepository(IEmpresaRepository inner, IFusionCache cache)
    {
        _inner = inner;
        _cache = cache;
    }

    public async Task<Empresa?> GetByIdAsync(EmpresaId id, CancellationToken ct)
    {
        return await _cache.GetOrSetAsync(
            $"{Prefix}-{id.Value}",
            async (_, ct2) => await _inner.GetByIdAsync(id, ct2),
            TimeSpan.FromMinutes(10),
            ct);
    }

    // Write-through: invalidate cache on mutations
    public void Add(Empresa empresa)
    {
        _inner.Add(empresa);
        // Cache will be populated on next read
    }

    public void Update(Empresa empresa)
    {
        _inner.Update(empresa);
        _cache.Remove($"{Prefix}-{empresa.Id.Value}");
    }
}

// --- 3. Registration with Scrutor ---

// Handler decorators (open generic)
// Order: outermost decorator is registered FIRST
// Pipeline: Logging → Validation → Handler
services.Decorate(typeof(ICommandHandler<>), typeof(LoggingCommandHandlerDecorator<>));
services.Decorate(typeof(ICommandHandler<>), typeof(ValidationCommandHandlerDecorator<>));

// Query caching (only for ICachedQuery)
services.Decorate(typeof(IQueryHandler<,>), typeof(CachingQueryHandlerDecorator<,>));

// Repository decorator
services.AddScoped<IEmpresaRepository, EmpresaRepository>();
services.Decorate<IEmpresaRepository, CachingEmpresaRepository>();

// --- 4. ICachedQuery marker interface ---

public interface ICachedQuery<TResponse> : IQuery<TResponse>
{
    string CacheKey { get; }
    TimeSpan Expiration { get; }
}

// Usage: query opts into caching by implementing ICachedQuery
public sealed record GetEmpresaQuery(EmpresaId Id)
    : ICachedQuery<EmpresaResponse>
{
    public string CacheKey => $"empresa-{Id.Value}";
    public TimeSpan Expiration => TimeSpan.FromMinutes(10);
}
