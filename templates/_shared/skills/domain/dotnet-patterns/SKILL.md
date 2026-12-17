---
name: dotnet-patterns
description: "Design patterns for .NET backends: Strategy, Decorator, Builder, Factory, Specification, Options, Resilience (Polly v8 / Microsoft.Extensions.Resilience). Trigger: design patterns, Polly, ResiliencePipeline, retry, circuit breaker."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.1"
---

## When to Use

- Implementing any GoF or application-level pattern in .NET
- Deciding which pattern fits a problem
- Applying cross-cutting concerns (logging, validation, caching) via decorators
- Building validation chains or rule engines
- Configuring typed settings with the Options pattern
- Adding resilience (retry, circuit breaker, timeout) to HTTP calls
- Choosing between Strategy, Factory, or simple DI for polymorphism

---

## Critical Rules

```
PHILOSOPHY: Milan focuses on APPLIED patterns, not academic GoF theory.
Patterns are tools — use the simplest one that solves the problem.

✅ Strategy Pattern: Use DI + interface for runtime polymorphism (document processors, payment providers)
✅ Decorator Pattern: Use Scrutor for cross-cutting (caching, logging, validation, retry)
✅ Builder Pattern: Use for complex object construction with many optional params
✅ Factory Pattern: Use when object creation depends on runtime data (not just DI)
✅ Specification Pattern: Use for composable query filters on repositories
✅ Options Pattern: ALWAYS use IConfigureOptions<T> for typed configuration
✅ Result Pattern: ALWAYS return Result<T> instead of throwing exceptions for expected failures
✅ Resilience: ALWAYS use Polly v8 ResiliencePipelineBuilder for external calls
✅ Functional Composition: Use Func[] arrays + LINQ for validation chains

❌ NEVER: Use patterns for the sake of patterns — if a simple if/else works, use it
❌ NEVER: new HttpClient() directly — always IHttpClientFactory
❌ NEVER: Throw exceptions for business rule violations — use Result<T>
❌ NEVER: Put cross-cutting logic inside business handlers — use decorators
❌ NEVER: Use Service Locator (resolving from IServiceProvider manually) — use DI
❌ NEVER: Use Polly v7 Policy / WrapAsync — always ResiliencePipelineBuilder (v8)
❌ NEVER: Retry a non-idempotent operation without an idempotency key
```

---

## Pattern Decision Tree

```
Need to choose algorithm/behavior at runtime?
  └─ Known at DI registration time?         → Strategy via DI (interface + implementations)
  └─ Known at request time (user input)?     → Strategy via Factory (resolve from dictionary/switch)

Need to add behavior without modifying existing code?
  └─ Same interface, wrapping original?      → Decorator via Scrutor
  └─ Cross-cutting on CQRS handlers?         → Pipeline Decorator (ValidationDecorator, LoggingDecorator)
  └─ HTTP middleware level?                   → ASP.NET Middleware

Need complex object creation?
  └─ Many optional parameters?               → Builder Pattern (fluent API)
  └─ Creation depends on runtime data?        → Factory Method
  └─ Need to create families of objects?      → Abstract Factory (rare in .NET — prefer DI)

Need composable query filters?               → Specification Pattern

Need configuration binding?                  → Options Pattern (IConfigureOptions<T>)

Need error handling without exceptions?       → Result Pattern

Need retry/timeout/circuit breaker?           → Polly v8 Resilience Pipeline

Need validation chain?                        → Functional Composition (Func[]) or FluentValidation
```

---

## 1. Strategy Pattern (via DI)

The most common pattern in .NET backends. Used for document processing, payment providers, notification channels, export formats, etc.

### When to Use
- Multiple implementations of the same behavior
- The implementation is known at registration time OR resolved at runtime
- You want to add new strategies without modifying existing code (Open/Closed Principle)

### Implementation A: Simple DI (known at compile time)

```csharp
// Contract
public interface INotificationSender
{
    Task SendAsync(string recipient, string message, CancellationToken ct);
}

// Implementations
internal sealed class EmailNotificationSender : INotificationSender { ... }
internal sealed class SmsNotificationSender : INotificationSender { ... }

// Registration — inject the one you need
services.AddScoped<INotificationSender, EmailNotificationSender>();
```

### Implementation B: Strategy Factory (resolved at runtime)

```csharp
// Contract
public interface IDocumentProcessor
{
    Task<Result> ProcessAsync(RawDocument document, CancellationToken ct);
}

// Factory that resolves the right strategy
internal sealed class DocumentProcessorFactory
{
    private readonly IServiceProvider _serviceProvider;

    public DocumentProcessorFactory(IServiceProvider serviceProvider)
        => _serviceProvider = serviceProvider;

    public IDocumentProcessor Create(string documentType)
        => documentType switch
        {
            "BPS" => _serviceProvider.GetRequiredService<BPSDocumentProcessor>(),
            "MTSS" => _serviceProvider.GetRequiredService<MTSSDocumentProcessor>(),
            "RECIBO" => _serviceProvider.GetRequiredService<ReciboDocumentProcessor>(),
            _ => throw new InvalidOperationException($"No processor for '{documentType}'")
        };
}

// Registration
services.AddTransient<BPSDocumentProcessor>();
services.AddTransient<MTSSDocumentProcessor>();
services.AddTransient<ReciboDocumentProcessor>();
services.AddScoped<DocumentProcessorFactory>();
```

### Implementation C: Keyed Services (.NET 8+)

```csharp
// Registration with key
services.AddKeyedScoped<IDocumentProcessor, BPSDocumentProcessor>("BPS");
services.AddKeyedScoped<IDocumentProcessor, MTSSDocumentProcessor>("MTSS");
services.AddKeyedScoped<IDocumentProcessor, ReciboDocumentProcessor>("RECIBO");

// Resolution
public class ProcessDocumentHandler(IServiceProvider sp)
{
    public async Task<Result> Handle(ProcessDocumentCommand command, CancellationToken ct)
    {
        var processor = sp.GetRequiredKeyedService<IDocumentProcessor>(command.DocumentType);
        return await processor.ProcessAsync(command.Document, ct);
    }
}
```

---

## 2. Decorator Pattern (via Scrutor)

Used for cross-cutting concerns: caching, logging, validation, retry, metrics. The decorator wraps the real implementation with the SAME interface.

### When to Use
- Add behavior (logging, caching, retry) without modifying the original class
- Compose multiple behaviors (logging + caching + validation)
- Apply Open/Closed Principle on existing services

### Implementation: Caching Decorator

```csharp
// Original repository
internal sealed class EmpresaRepository : IEmpresaRepository
{
    public async Task<Empresa?> GetByIdAsync(EmpresaId id, CancellationToken ct)
    {
        return await _context.Empresas.FindAsync(new object[] { id }, ct);
    }
}

// Caching decorator — same interface, wraps original
internal sealed class CachingEmpresaRepository : IEmpresaRepository
{
    private readonly IEmpresaRepository _inner;
    private readonly IFusionCache _cache;

    public CachingEmpresaRepository(IEmpresaRepository inner, IFusionCache cache)
    {
        _inner = inner;
        _cache = cache;
    }

    public async Task<Empresa?> GetByIdAsync(EmpresaId id, CancellationToken ct)
    {
        string key = $"empresa-{id.Value}";
        return await _cache.GetOrSetAsync(key,
            async (ctx, ct2) => await _inner.GetByIdAsync(id, ct2),
            options: new FusionCacheEntryOptions { Duration = TimeSpan.FromMinutes(5) },
            token: ct);
    }
}

// Registration with Scrutor — order matters (outermost first)
services.AddScoped<IEmpresaRepository, EmpresaRepository>();
services.Decorate<IEmpresaRepository, CachingEmpresaRepository>();
```

### CQRS Handler Decorators

```csharp
// Logging decorator for all command handlers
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
        string commandName = typeof(TCommand).Name;
        _logger.LogInformation("Handling {Command}", commandName);

        var stopwatch = Stopwatch.StartNew();
        var result = await _inner.Handle(command, ct);
        stopwatch.Stop();

        if (result.IsSuccess)
            _logger.LogInformation("Completed {Command} in {Elapsed}ms",
                commandName, stopwatch.ElapsedMilliseconds);
        else
            _logger.LogWarning("Failed {Command} in {Elapsed}ms: {Error}",
                commandName, stopwatch.ElapsedMilliseconds, result.Error);

        return result;
    }
}

// Validation decorator
internal sealed class ValidationCommandHandlerDecorator<TCommand>
    : ICommandHandler<TCommand> where TCommand : ICommand
{
    private readonly ICommandHandler<TCommand> _inner;
    private readonly IEnumerable<IValidator<TCommand>> _validators;

    public async Task<Result> Handle(TCommand command, CancellationToken ct)
    {
        var failures = _validators
            .Select(v => v.Validate(command))
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToArray();

        if (failures.Length != 0)
            return Result.Failure(new ValidationError(
                failures.Select(f => new Error(f.PropertyName, f.ErrorMessage)).ToArray()));

        return await _inner.Handle(command, ct);
    }
}

// Registration — outermost to innermost
services.Decorate(typeof(ICommandHandler<>), typeof(LoggingCommandHandlerDecorator<>));
services.Decorate(typeof(ICommandHandler<>), typeof(ValidationCommandHandlerDecorator<>));
// Pipeline: Logging → Validation → Actual Handler
```

---

## 3. Builder Pattern

Used for complex object construction where the constructor would have too many parameters.

### When to Use
- Object has many optional parameters
- Construction involves multiple steps
- You want a fluent API for readability
- Tests need to create complex objects with defaults

### Implementation: Domain Entity Builder (for tests)

```csharp
// Builder for creating test data
public sealed class EmpresaBuilder
{
    private Rut _rut = Rut.Create("123456789012");
    private string _nombre = "Empresa Test S.A.";
    private string _nombreCorto = "TEST";
    private NaturalezaJuridica _naturaleza = NaturalezaJuridica.SA;
    private EstadoEmpresa _estado = EstadoEmpresa.Activa;
    private string? _representante;
    private Email? _emailPrimario;

    public EmpresaBuilder WithRut(string rut)
    {
        _rut = Rut.Create(rut);
        return this;
    }

    public EmpresaBuilder WithNombre(string nombre)
    {
        _nombre = nombre;
        return this;
    }

    public EmpresaBuilder WithRepresentante(string representante)
    {
        _representante = representante;
        return this;
    }

    public EmpresaBuilder Inactiva()
    {
        _estado = EstadoEmpresa.Inactiva;
        return this;
    }

    public Empresa Build()
    {
        return Empresa.Create(
            _rut, _nombre, _nombreCorto, _naturaleza,
            _representante, _emailPrimario);
    }
}

// Usage in tests
var empresa = new EmpresaBuilder()
    .WithRut("210987654321")
    .WithNombre("ACME Corp")
    .WithRepresentante("Juan Perez")
    .Inactiva()
    .Build();
```

### Implementation: Query Builder (for dynamic queries)

```csharp
public sealed class ArchivoQueryBuilder
{
    private readonly StringBuilder _sql = new("SELECT * FROM doc.archivos WHERE 1=1");
    private readonly DynamicParameters _params = new();

    public ArchivoQueryBuilder ForEmpresa(EmpresaId empresaId)
    {
        _sql.Append(" AND empresa_id = @EmpresaId");
        _params.Add("EmpresaId", empresaId.Value);
        return this;
    }

    public ArchivoQueryBuilder ForPeriodo(int anio, int mes)
    {
        _sql.Append(" AND anio = @Anio AND mes = @Mes");
        _params.Add("Anio", anio);
        _params.Add("Mes", mes);
        return this;
    }

    public ArchivoQueryBuilder WithEstado(EstadoProcesamiento estado)
    {
        _sql.Append(" AND estado_procesamiento = @Estado");
        _params.Add("Estado", (int)estado);
        return this;
    }

    public (string Sql, DynamicParameters Parameters) Build()
        => (_sql.ToString(), _params);
}
```

---

## 4. Factory Pattern

Used when object creation depends on runtime data that is NOT available at DI registration time.

### When to Use
- Creation logic depends on runtime input (user input, config, document type)
- You need to encapsulate complex creation logic
- Different from Strategy: Factory CREATES, Strategy EXECUTES

### Implementation

```csharp
// What the factory creates
public interface IExportService
{
    Task<byte[]> ExportAsync<T>(IEnumerable<T> data, CancellationToken ct);
}

internal sealed class ExcelExportService : IExportService { ... }
internal sealed class PdfExportService : IExportService { ... }
internal sealed class CsvExportService : IExportService { ... }

// Factory
internal sealed class ExportServiceFactory
{
    private readonly IServiceProvider _sp;

    public ExportServiceFactory(IServiceProvider sp) => _sp = sp;

    public IExportService Create(ExportFormat format) => format switch
    {
        ExportFormat.Excel => _sp.GetRequiredService<ExcelExportService>(),
        ExportFormat.Pdf => _sp.GetRequiredService<PdfExportService>(),
        ExportFormat.Csv => _sp.GetRequiredService<CsvExportService>(),
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };
}
```

---

## 5. Specification Pattern

Used for composable, reusable query predicates on repositories. Avoids polluting repositories with dozens of query methods.

### When to Use
- Repository has many similar query methods with different filters
- You need to compose filters dynamically (AND/OR)
- Business rules define query criteria

### Implementation

```csharp
// Parameter-rebinding visitor — required for EF Core-translatable expression composition.
// Expression.Invoke / InvocationExpression is NOT translatable by EF Core's LINQ provider.
// This visitor rewrites the second expression's parameter to match the first's,
// then combines bodies with AndAlso/OrElse — producing a clean, translatable lambda.
internal sealed class ReplaceExpressionVisitor : ExpressionVisitor
{
    private readonly Expression _oldValue;
    private readonly Expression _newValue;

    public ReplaceExpressionVisitor(Expression oldValue, Expression newValue)
    {
        _oldValue = oldValue;
        _newValue = newValue;
    }

    public override Expression Visit(Expression? node)
        => (node == _oldValue ? _newValue : base.Visit(node))!;
}

// Base specification
public abstract class Specification<T> where T : class
{
    public abstract Expression<Func<T, bool>> ToExpression();

    public Specification<T> And(Specification<T> other)
        => new AndSpecification<T>(this, other);

    public Specification<T> Or(Specification<T> other)
        => new OrSpecification<T>(this, other);

    public Specification<T> Not()
        => new NotSpecification<T>(this);
}

// AndSpecification — composes via parameter rebinding (EF Core translatable)
internal sealed class AndSpecification<T> : Specification<T> where T : class
{
    private readonly Expression<Func<T, bool>> _expression;

    public AndSpecification(Specification<T> left, Specification<T> right)
    {
        var leftExpr  = left.ToExpression();
        var rightExpr = right.ToExpression();

        var visitor      = new ReplaceExpressionVisitor(rightExpr.Parameters[0], leftExpr.Parameters[0]);
        var replacedBody = visitor.Visit(rightExpr.Body);

        _expression = Expression.Lambda<Func<T, bool>>(
            Expression.AndAlso(leftExpr.Body, replacedBody),
            leftExpr.Parameters[0]);
    }

    public override Expression<Func<T, bool>> ToExpression() => _expression;
}

// OrSpecification — same rebinding approach
internal sealed class OrSpecification<T> : Specification<T> where T : class
{
    private readonly Expression<Func<T, bool>> _expression;

    public OrSpecification(Specification<T> left, Specification<T> right)
    {
        var leftExpr  = left.ToExpression();
        var rightExpr = right.ToExpression();

        var visitor      = new ReplaceExpressionVisitor(rightExpr.Parameters[0], leftExpr.Parameters[0]);
        var replacedBody = visitor.Visit(rightExpr.Body);

        _expression = Expression.Lambda<Func<T, bool>>(
            Expression.OrElse(leftExpr.Body, replacedBody),
            leftExpr.Parameters[0]);
    }

    public override Expression<Func<T, bool>> ToExpression() => _expression;
}

// NotSpecification
internal sealed class NotSpecification<T> : Specification<T> where T : class
{
    private readonly Specification<T> _inner;
    public NotSpecification(Specification<T> inner) => _inner = inner;

    public override Expression<Func<T, bool>> ToExpression()
    {
        var expr = _inner.ToExpression();
        return Expression.Lambda<Func<T, bool>>(
            Expression.Not(expr.Body),
            expr.Parameters[0]);
    }
}

// Concrete specifications
public sealed class EntityActiveSpec : Specification<Order>
{
    public override Expression<Func<Order, bool>> ToExpression()
        => order => order.Status == OrderStatus.Active;
}

public sealed class EntityByCustomerSpec : Specification<Order>
{
    private readonly Guid _customerId;
    public EntityByCustomerSpec(Guid customerId) => _customerId = customerId;

    public override Expression<Func<Order, bool>> ToExpression()
        => order => order.CustomerId == _customerId;
}

// Repository usage
public interface IRepository<T> where T : class
{
    Task<List<T>> ListAsync(Specification<T> spec, CancellationToken ct);
    Task<T?> FirstOrDefaultAsync(Specification<T> spec, CancellationToken ct);
    Task<int> CountAsync(Specification<T> spec, CancellationToken ct);
}

// Repository implementation — applies spec as a translatable WHERE clause
internal sealed class Repository<T> : IRepository<T> where T : class
{
    private readonly ApplicationDbContext _context;
    public Repository(ApplicationDbContext context) => _context = context;

    public async Task<List<T>> ListAsync(Specification<T> spec, CancellationToken ct)
        => await _context.Set<T>().Where(spec.ToExpression()).ToListAsync(ct);

    public async Task<T?> FirstOrDefaultAsync(Specification<T> spec, CancellationToken ct)
        => await _context.Set<T>().FirstOrDefaultAsync(spec.ToExpression(), ct);

    public async Task<int> CountAsync(Specification<T> spec, CancellationToken ct)
        => await _context.Set<T>().CountAsync(spec.ToExpression(), ct);
}

// Composing specifications — all composed specs are EF Core translatable
var spec = new EntityActiveSpec()
    .And(new EntityByCustomerSpec(customerId));

var orders = await _repository.ListAsync(spec, ct);
```

---

## 6. Options Pattern

ALWAYS use for configuration. Never read `IConfiguration` keys as raw strings.

### When to Use
- Any configuration section that maps to a class
- Validation of configuration at startup
- Configuration that needs DI access to compute values

### Implementation

```csharp
// Options class
public sealed class PythonOptions
{
    public const string SectionName = "Python";

    public string ScriptPath { get; init; } = string.Empty;
    public string ExecutablePath { get; init; } = string.Empty;
    public int MaxConcurrentProcesses { get; init; } = 4;
    public int TimeoutSeconds { get; init; } = 300;
    public bool EnableLogging { get; init; } = true;
}

// Setup class (preferred over Configure<T> for validation)
internal sealed class PythonOptionsSetup : IConfigureOptions<PythonOptions>
{
    private readonly IConfiguration _configuration;

    public PythonOptionsSetup(IConfiguration configuration)
        => _configuration = configuration;

    public void Configure(PythonOptions options)
        => _configuration.GetSection(PythonOptions.SectionName).Bind(options);
}

// Validation at startup
internal sealed class PythonOptionsValidator : IValidateOptions<PythonOptions>
{
    public ValidateOptionsResult Validate(string? name, PythonOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ScriptPath))
            return ValidateOptionsResult.Fail("Python ScriptPath is required.");

        if (options.MaxConcurrentProcesses < 1 || options.MaxConcurrentProcesses > 20)
            return ValidateOptionsResult.Fail("MaxConcurrentProcesses must be between 1 and 20.");

        return ValidateOptionsResult.Success;
    }
}

// Registration
services.ConfigureOptions<PythonOptionsSetup>();
services.AddSingleton<IValidateOptions<PythonOptions>, PythonOptionsValidator>();
services.AddOptionsWithValidateOnStart<PythonOptions>();  // Fails fast at startup

// Injection
public class PythonExtractor(IOptions<PythonOptions> options)
{
    private readonly PythonOptions _options = options.Value;
}
```

### IOptions vs IOptionsSnapshot vs IOptionsMonitor

```
IOptions<T>         → Singleton. Read ONCE at startup. Default choice.
IOptionsSnapshot<T> → Scoped. Re-reads per request. Use if config changes at runtime.
IOptionsMonitor<T>  → Singleton. Notifies on change. Use for long-lived services.
```

---

## 7. Resilience Pattern (Polly v8 / Microsoft.Extensions.Resilience)

ALWAYS use for external HTTP calls and any unreliable I/O. Use `ResiliencePipelineBuilder` (Polly v8).

> Full code examples → [references/resilience.md](references/resilience.md)

### Required Packages

```bash
dotnet add package Polly
dotnet add package Microsoft.Extensions.Resilience          # AddResiliencePipeline — non-HTTP pipelines
dotnet add package Microsoft.Extensions.Http.Resilience     # AddStandardResilienceHandler + AddResilienceHandler on IHttpClientBuilder
```

`AddStandardResilienceHandler()` and `AddResilienceHandler()` on an `IHttpClientBuilder` require `Microsoft.Extensions.Http.Resilience`. `AddResiliencePipeline()` for non-HTTP pipelines uses `Microsoft.Extensions.Resilience`.

### Hard Rules

```
❌ NEVER use Polly v7 Policy / PolicyWrap / WrapAsync — it is deprecated.
   ALWAYS use ResiliencePipelineBuilder / ResiliencePipelineBuilder<T>.

❌ NEVER retry a non-idempotent operation (POST without idempotency key).
   Only retry GET, PUT, DELETE or operations that are idempotent by design.

✅ ALWAYS catch BrokenCircuitException and TimeoutRejectedException
   and convert them to Result.Failure — do not let them propagate as unhandled.
```

### The 5 Strategies (outer→inner order matters)

| Strategy | Purpose | Key options |
|----------|---------|-------------|
| **Fallback** | Last-resort handler when everything fails | `FallbackAction`, `ShouldHandle` |
| **Circuit Breaker** | Stop calls to dead service, give it breathing room | `FailureRatio`, `SamplingDuration`, `BreakDuration` |
| **Retry** | Retry transient failures with backoff | `MaxRetryAttempts`, `BackoffType`, `UseJitter` |
| **Timeout** | Per-attempt time cap | `Timeout` (TimeSpan) |
| **Hedging** | Race parallel requests; first wins | `MaxHedgedAttempts`, `Delay` |

**Recommended retry strategy:** `BackoffType = Exponential` + `UseJitter = true` (avoids retry storms in distributed systems).

### Decision Gate

```
External HTTP call?
  └─ Simple / standard needs?      → AddStandardResilienceHandler() (one-liner)
                                     Requires: Microsoft.Extensions.Http.Resilience
  └─ Custom thresholds / Fallback? → AddResilienceHandler("name", builder => ...)
                                     Requires: Microsoft.Extensions.Http.Resilience

Non-HTTP (DB, file, subprocess)?   → AddResiliencePipeline("name", builder => ...)
                                     Requires: Microsoft.Extensions.Resilience

Need hedging (latency-sensitive reads)?  → AddHedging inside AddResilienceHandler
Need fallback (alerts / cached data)?    → AddFallback BEFORE AddRetry in the pipeline
```

### HttpClient — Standard Pipeline (one-liner)

Registers: Rate Limiter → Total Timeout → Retry → Circuit Breaker → Attempt Timeout

```csharp
services.AddHttpClient<PaymentApiClient>(client =>
{
    client.BaseAddress = new Uri("https://api.payments.example.com");
    client.Timeout = TimeSpan.FromSeconds(60);   // global hard cap
})
.AddStandardResilienceHandler();   // all defaults via HttpStandardResilienceOptions
```

### HttpClient — Custom Pipeline

```csharp
services.AddHttpClient<OrderApiClient>(client =>
    client.BaseAddress = new Uri("https://api.orders.example.com"))
.AddResilienceHandler("orders-pipeline", builder =>
{
    builder
        .AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 4,
            Delay            = TimeSpan.FromSeconds(3),
            BackoffType      = DelayBackoffType.Exponential,
            UseJitter        = true,
            ShouldHandle     = new PredicateBuilder<HttpResponseMessage>()
                .Handle<HttpRequestException>()
                .HandleResult(r => !r.IsSuccessStatusCode)
        })
        .AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
        {
            FailureRatio      = 0.5,
            SamplingDuration  = TimeSpan.FromSeconds(10),
            MinimumThroughput = 8,
            BreakDuration     = TimeSpan.FromSeconds(30)
        })
        .AddTimeout(TimeSpan.FromSeconds(10));   // per attempt
});
```

### Non-HTTP Pipeline (subprocess, file I/O, DB)

```csharp
services.AddResiliencePipeline("file-ops", builder =>
{
    builder
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle     = new PredicateBuilder()
                .Handle<IOException>()
                .Handle<UnauthorizedAccessException>(),
            BackoffType      = DelayBackoffType.Exponential,
            UseJitter        = true,
            MaxRetryAttempts = 3,
            Delay            = TimeSpan.FromSeconds(2)
        })
        .AddTimeout(TimeSpan.FromSeconds(30));
});

// Resolve via ResiliencePipelineProvider<string>
public class FileProcessor(ResiliencePipelineProvider<string> pipelines)
{
    public async Task ProcessAsync(string path, CancellationToken ct)
    {
        var pipeline = pipelines.GetPipeline("file-ops");
        await pipeline.ExecuteAsync(async token =>
            await File.WriteAllTextAsync(path, "...", token), ct);
    }
}
```

---

## 8. Functional Composition (Validation Chains)

Replace imperative if/else chains with composable function arrays.

### Implementation

```csharp
// Composable validation rules
private static readonly Func<string, Result>[] RutValidations =
{
    rut => !string.IsNullOrWhiteSpace(rut)
        ? Result.Success()
        : Result.Failure(RutErrors.Empty),

    rut => rut.Length == 12
        ? Result.Success()
        : Result.Failure(RutErrors.InvalidLength),

    rut => rut.All(char.IsDigit)
        ? Result.Success()
        : Result.Failure(RutErrors.InvalidFormat),
};

public static Result Validate(string rut)
{
    var firstFailure = RutValidations
        .Select(validate => validate(rut))
        .FirstOrDefault(result => result.IsFailure);

    return firstFailure ?? Result.Success();
}

// To collect ALL errors instead of first:
public static Result ValidateAll(string rut)
{
    var errors = RutValidations
        .Select(validate => validate(rut))
        .Where(result => result.IsFailure)
        .Select(result => result.Error)
        .ToArray();

    return errors.Length > 0
        ? Result.Failure(new ValidationError(errors))
        : Result.Success();
}
```

---

## 9. Pessimistic Locking (EF Core + PostgreSQL)

For high-contention scenarios. Use `FOR UPDATE` in raw SQL via EF Core.

### Implementation

```csharp
public async Task<Periodo?> GetWithLockAsync(PeriodoId id, CancellationToken ct)
{
    return await _context.Periodos
        .FromSql($"""
            SELECT id, anio, mes, estado, fecha_apertura, fecha_cierre
            FROM prd.periodos
            WHERE id = {id.Value}
            FOR UPDATE NOWAIT
            """)
        .SingleOrDefaultAsync(ct);
}

// For queue-like patterns (Outbox processor):
// FOR UPDATE SKIP LOCKED — skip rows being processed by other workers
```

---

## Anti-Patterns

```
❌ God Factory: Factory that creates 50+ types — break into smaller focused factories
❌ Decorator Hell: 10+ decorators stacked — consolidate related concerns
❌ Specification Overuse: Simple WHERE clause doesn't need a Specification class
❌ Builder for 2 params: If constructor has ≤3 required params, just use the constructor
❌ Strategy for 1 implementation: If there's only one impl, just inject the concrete class
❌ Service Locator: Resolving services from IServiceProvider in business logic
❌ Pattern Name in Class Name: Avoid "EmpresaStrategy", "EmpresaFactory" — name by behavior
❌ Abstract Factory in .NET: Almost never needed — DI container IS your abstract factory
```

---

## Resources

- **Assets**: See [assets/](assets/) for complete code examples
- **References**: See [references/resilience.md](references/resilience.md) for full Polly v8 strategy examples, strategy-order rules, and HttpClient integration patterns
- **Reference**: Milan Jovanovic's blog (milanjovanovic.tech)
