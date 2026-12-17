// =============================================================================
// OPTIONS PATTERN + RESILIENCE PATTERN — Configuration and fault tolerance
// =============================================================================

// ========================
// OPTIONS PATTERN
// ========================

// --- 1. Options Class ---

public sealed class PythonOptions
{
    public const string SectionName = "Python";

    public string ScriptPath { get; init; } = string.Empty;
    public string ExecutablePath { get; init; } = string.Empty;
    public int MaxConcurrentProcesses { get; init; } = 4;
    public int ScriptTimeoutSeconds { get; init; } = 300;
    public int SemaphoreWaitSeconds { get; init; } = 60;
    public int MaxRetries { get; init; } = 2;
    public bool EnableLogging { get; init; } = true;
}

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string AclcorpPath { get; init; } = string.Empty;
    public string EftPath { get; init; } = string.Empty;
    public string TempPath { get; init; } = string.Empty;
    public int SyncIntervalHours { get; init; } = 3;
    public int MaxFileAgeDays { get; init; } = 90;
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Secret { get; init; } = string.Empty;
    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public int ExpirationMinutes { get; init; } = 60;
    public int RefreshExpirationDays { get; init; } = 7;
}

// --- 2. Setup Class (binds from configuration, can use DI) ---

internal sealed class PythonOptionsSetup : IConfigureOptions<PythonOptions>
{
    private readonly IConfiguration _configuration;

    public PythonOptionsSetup(IConfiguration configuration)
        => _configuration = configuration;

    public void Configure(PythonOptions options)
        => _configuration.GetSection(PythonOptions.SectionName).Bind(options);
}

// --- 3. Validation (fails fast at startup if invalid) ---

internal sealed class PythonOptionsValidator : IValidateOptions<PythonOptions>
{
    public ValidateOptionsResult Validate(string? name, PythonOptions options)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(options.ScriptPath))
            errors.Add("Python:ScriptPath is required.");

        if (string.IsNullOrWhiteSpace(options.ExecutablePath))
            errors.Add("Python:ExecutablePath is required.");

        if (options.MaxConcurrentProcesses is < 1 or > 20)
            errors.Add("Python:MaxConcurrentProcesses must be between 1 and 20.");

        if (options.ScriptTimeoutSeconds < 30)
            errors.Add("Python:ScriptTimeoutSeconds must be at least 30.");

        return errors.Count > 0
            ? ValidateOptionsResult.Fail(errors)
            : ValidateOptionsResult.Success;
    }
}

internal sealed class StorageOptionsValidator : IValidateOptions<StorageOptions>
{
    public ValidateOptionsResult Validate(string? name, StorageOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.AclcorpPath))
            return ValidateOptionsResult.Fail("Storage:AclcorpPath is required.");

        if (string.IsNullOrWhiteSpace(options.EftPath))
            return ValidateOptionsResult.Fail("Storage:EftPath is required.");

        return ValidateOptionsResult.Success;
    }
}

// --- 4. Registration ---

// In module's DependencyInjection.cs:
services.ConfigureOptions<PythonOptionsSetup>();
services.AddSingleton<IValidateOptions<PythonOptions>, PythonOptionsValidator>();
services.AddOptionsWithValidateOnStart<PythonOptions>(); // Fails at startup!

services.ConfigureOptions<StorageOptionsSetup>();
services.AddSingleton<IValidateOptions<StorageOptions>, StorageOptionsValidator>();
services.AddOptionsWithValidateOnStart<StorageOptions>();

// --- 5. Usage ---

// In a service — prefer IOptions<T> (singleton, read once):
internal sealed class PythonProcessExtractor : IPythonExtractor
{
    private readonly PythonOptions _options;
    private readonly SemaphoreSlim _semaphore;

    public PythonProcessExtractor(IOptions<PythonOptions> options)
    {
        _options = options.Value;
        _semaphore = new SemaphoreSlim(
            _options.MaxConcurrentProcesses,
            _options.MaxConcurrentProcesses);
    }
}

// In a background job — prefer IOptionsMonitor<T> (singleton that refreshes):
internal sealed class SyncEFTJob : IJob
{
    private readonly IOptionsMonitor<StorageOptions> _options;

    public SyncEFTJob(IOptionsMonitor<StorageOptions> options)
        => _options = options;

    public async Task Execute(IJobExecutionContext context)
    {
        var current = _options.CurrentValue; // Always reads latest
        // ...
    }
}

// ========================
// RESILIENCE PATTERN (Polly v8)
// ========================

// --- 1. Standard HTTP Resilience (one-liner) ---

// Adds: Rate Limiter -> Total Timeout -> Retry -> Circuit Breaker -> Attempt Timeout
services.AddHttpClient<ExternalComplianceApi>(client =>
{
    client.BaseAddress = new Uri("https://api.bps.gub.uy");
    client.Timeout = TimeSpan.FromSeconds(30);
})
.AddStandardResilienceHandler();

// --- 2. Custom Pipeline for Python Execution ---

services.AddResiliencePipeline("python-execution", builder =>
{
    builder
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder()
                .Handle<TimeoutException>()
                .Handle<IOException>()
                .Handle<InvalidOperationException>(
                    ex => ex.Message.Contains("empty response")),
            Delay = TimeSpan.FromSeconds(5),
            MaxRetryAttempts = 2,
            BackoffType = DelayBackoffType.Constant,
            UseJitter = false,  // Deterministic for subprocess
            OnRetry = static args =>
            {
                // Log retry attempt
                return default;
            }
        })
        .AddTimeout(new TimeoutStrategyOptions
        {
            Timeout = TimeSpan.FromMinutes(5),
            OnTimeout = static args =>
            {
                // Log timeout, kill process if needed
                return default;
            }
        });
});

// --- 3. Custom Pipeline for File System Operations ---

services.AddResiliencePipeline("filesystem-ops", builder =>
{
    builder
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder()
                .Handle<IOException>()
                .Handle<UnauthorizedAccessException>(),
            Delay = TimeSpan.FromSeconds(2),
            MaxRetryAttempts = 3,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true
        })
        .AddCircuitBreaker(new CircuitBreakerStrategyOptions
        {
            FailureRatio = 0.5,
            SamplingDuration = TimeSpan.FromMinutes(1),
            MinimumThroughput = 5,
            BreakDuration = TimeSpan.FromSeconds(30)
        });
});

// --- 4. Usage ---

internal sealed class PythonProcessExtractor : IPythonExtractor
{
    private readonly ResiliencePipelineProvider<string> _pipelineProvider;
    private readonly PythonOptions _options;

    public PythonProcessExtractor(
        ResiliencePipelineProvider<string> pipelineProvider,
        IOptions<PythonOptions> options)
    {
        _pipelineProvider = pipelineProvider;
        _options = options.Value;
    }

    public async Task<Result<ExtractedData>> ExtractAsync(
        string filePath,
        string documentType,
        CancellationToken ct)
    {
        var pipeline = _pipelineProvider.GetPipeline("python-execution");

        try
        {
            var result = await pipeline.ExecuteAsync(async token =>
            {
                return await RunPythonProcessAsync(filePath, documentType, token);
            }, ct);

            return result;
        }
        catch (TimeoutRejectedException)
        {
            return Result<ExtractedData>.Failure(
                PythonErrors.Timeout(_options.ScriptTimeoutSeconds));
        }
        catch (BrokenCircuitException)
        {
            return Result<ExtractedData>.Failure(
                PythonErrors.CircuitOpen);
        }
    }
}
