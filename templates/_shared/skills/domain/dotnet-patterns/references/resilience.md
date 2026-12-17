# Resilience Reference — Polly v8 / Microsoft.Extensions.Resilience

> Deep reference for the Resilience section in SKILL.md.
> All examples use Polly v8 (`ResiliencePipelineBuilder`) — NOT the deprecated v7 `Policy` / `WrapAsync` API.

---

## Packages

```bash
dotnet add package Polly
dotnet add package Microsoft.Extensions.Resilience          # AddResiliencePipeline + AddResilienceHandler
dotnet add package Microsoft.Extensions.Http.Resilience     # AddStandardResilienceHandler + AddResilienceHandler on HttpClient
```

---

## The 5 Resilience Strategies

### 1. Retry — Exponential Backoff + Jitter (recommended default)

```csharp
using Polly;
using Polly.Retry;

// Standalone pipeline (non-HTTP)
var pipeline = new ResiliencePipelineBuilder()
    .AddRetry(new RetryStrategyOptions
    {
        ShouldHandle = new PredicateBuilder()
            .Handle<HttpRequestException>()
            .Handle<TimeoutException>(),
        BackoffType   = DelayBackoffType.Exponential,
        UseJitter     = true,   // avoids retry storms
        MaxRetryAttempts = 4,
        Delay         = TimeSpan.FromSeconds(2),
        OnRetry = args =>
        {
            Console.WriteLine($"Retry {args.AttemptNumber} after {args.RetryDelay}");
            return default;
        }
    })
    .Build();

// Usage
var result = await pipeline.ExecuteAsync(async ct =>
{
    var response = await httpClient.PostAsync("/api/orders", null, ct);
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadAsStringAsync(ct);
}, cancellationToken);
```

**Retry variants:**

| Type | `BackoffType` | `UseJitter` | When to use |
|------|--------------|-------------|-------------|
| Linear | `Constant` | false | Deterministic tests / subprocesses |
| Exponential | `Exponential` | false | When strict doubling is required |
| Exp + Jitter ✅ | `Exponential` | true | Default for distributed HTTP calls |
| Random | `Linear` | true | Lightweight random spread |

**Idempotency rule:** Only retry operations that are safe to call multiple times (GET, PUT, DELETE). Never auto-retry a non-idempotent POST unless the server is idempotent by design (e.g., uses idempotency keys).

---

### 2. Circuit Breaker

Stops requests to a failing service and gives it time to recover. Three states: **Closed** → **Open** → **Half-Open**.

```csharp
using Polly.CircuitBreaker;

var pipeline = new ResiliencePipelineBuilder()
    .AddCircuitBreaker(new CircuitBreakerStrategyOptions
    {
        FailureRatio      = 0.5,                         // 50% failures in window → open
        SamplingDuration  = TimeSpan.FromSeconds(10),    // measurement window
        MinimumThroughput = 8,                           // need at least 8 calls before acting
        BreakDuration     = TimeSpan.FromSeconds(30),    // stay open for 30 s
        ShouldHandle = new PredicateBuilder()
            .Handle<HttpRequestException>(),
        OnOpened  = args => { Console.WriteLine("Circuit opened"); return default; },
        OnClosed  = args => { Console.WriteLine("Circuit closed"); return default; },
        OnHalfOpened = args => { Console.WriteLine("Circuit half-open"); return default; }
    })
    .Build();
```

Catch `BrokenCircuitException` to return a graceful error instead of propagating:

```csharp
try
{
    await pipeline.ExecuteAsync(...);
}
catch (BrokenCircuitException)
{
    return Result.Failure(Errors.ServiceUnavailable);
}
```

---

### 3. Timeout

Ensures a request fails in a bounded time. Set a **global timeout** on `HttpClient` and a shorter **per-attempt timeout** in the pipeline.

```csharp
using Polly;

// Per-attempt timeout inside a retry+timeout combo
var pipeline = new ResiliencePipelineBuilder()
    .AddRetry(new RetryStrategyOptions
    {
        MaxRetryAttempts = 3,
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true,
        Delay = TimeSpan.FromSeconds(2)
    })
    .AddTimeout(TimeSpan.FromSeconds(10))   // per attempt
    .Build();
```

Catch `TimeoutRejectedException`:

```csharp
catch (TimeoutRejectedException)
{
    return Result.Failure(Errors.OperationTimeout);
}
```

---

### 4. Fallback

Executes an alternative action when all retries are exhausted. Use for alerts, cached responses, or safe defaults.

```csharp
using Polly.Fallback;

var pipeline = new ResiliencePipelineBuilder<HttpResponseMessage>()
    .AddFallback(new FallbackStrategyOptions<HttpResponseMessage>
    {
        ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
            .Handle<HttpRequestException>()
            .HandleResult(r => !r.IsSuccessStatusCode),
        FallbackAction = args =>
        {
            // Log, alert, return cached data, etc.
            return Outcome.FromResultAsValueTask(
                new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    })
    .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
    {
        MaxRetryAttempts = 3,
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true,
        Delay = TimeSpan.FromSeconds(2)
    })
    .Build();
```

> Strategy order is outer→inner. `AddFallback` before `AddRetry` means: Fallback wraps Retry wraps the actual call. When Retry exhausts its attempts, the exception bubbles to Fallback.

---

### 5. Hedging

Sends parallel backup requests when the original is slow. The first successful response wins; the rest are canceled. Trades extra resource use for lower tail latency.

```csharp
using Polly.Hedging;

var pipeline = new ResiliencePipelineBuilder<HttpResponseMessage>()
    .AddHedging(new HedgingStrategyOptions<HttpResponseMessage>
    {
        MaxHedgedAttempts = 2,                       // original + 2 backups
        Delay = TimeSpan.FromSeconds(1),             // wait before sending next attempt
        ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
            .Handle<HttpRequestException>()
            .HandleResult(r => !r.IsSuccessStatusCode),
        OnHedging = args =>
        {
            Console.WriteLine($"Hedging attempt {args.AttemptNumber}");
            return ValueTask.CompletedTask;
        }
    })
    .Build();
```

Use hedging only when you need minimal latency AND can afford duplicate resource usage (e.g., read-only queries to replicas).

---

## Strategy Order — Outer → Inner

When combining strategies in one builder the OUTERMOST strategy is added FIRST:

```
Outer (added first) wraps Inner (added last)
```

Typical ordering for HTTP:

```csharp
builder
    .AddFallback(...)        // 1st — outermost: catch everything
    .AddCircuitBreaker(...)  // 2nd — stop calls when service is dead
    .AddRetry(...)           // 3rd — retry transient failures
    .AddTimeout(...)         // 4th — innermost: per-attempt timeout
    .Build();
```

The standard pipeline (`AddStandardResilienceHandler`) uses: **Rate Limiter → Total Timeout → Retry → Circuit Breaker → Attempt Timeout**.

---

## HttpClient Integration

### Option A — Standard pipeline (opinionated default, one-liner)

`AddStandardResilienceHandler()` registers a pre-built pipeline with all five strategies using sensible defaults, configurable via `HttpStandardResilienceOptions`.

```csharp
services.AddHttpClient<PaymentApiClient>(client =>
{
    client.BaseAddress = new Uri("https://api.payments.example.com");
    client.Timeout = TimeSpan.FromSeconds(60);  // global hard cap
})
.AddStandardResilienceHandler();
```

To override defaults:

```csharp
.AddStandardResilienceHandler(options =>
{
    options.Retry.MaxRetryAttempts = 3;
    options.CircuitBreaker.FailureRatio = 0.4;
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(8);
});
```

### Option B — Named custom pipeline via AddResilienceHandler

```csharp
services.AddHttpClient<OrderApiClient>(client =>
{
    client.BaseAddress = new Uri("https://api.orders.example.com");
    client.Timeout = TimeSpan.FromSeconds(60);
})
.AddResilienceHandler("orders-pipeline", builder =>
{
    builder
        .AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 4,
            Delay = TimeSpan.FromSeconds(3),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                .Handle<HttpRequestException>()
                .HandleResult(response => !response.IsSuccessStatusCode)
        })
        .AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
        {
            FailureRatio = 0.5,
            SamplingDuration = TimeSpan.FromSeconds(10),
            MinimumThroughput = 8,
            BreakDuration = TimeSpan.FromSeconds(30),
            ShouldHandle = static args => ValueTask.FromResult(args is
            {
                Outcome.Result.StatusCode:
                    HttpStatusCode.RequestTimeout or
                    HttpStatusCode.TooManyRequests
            })
        })
        .AddTimeout(TimeSpan.FromSeconds(10));   // per attempt
});
```

`HttpRetryStrategyOptions` / `HttpCircuitBreakerStrategyOptions` are HTTP-aware variants that automatically handle `HttpResponseMessage` results.

### Option C — Non-HTTP named pipeline (for DB, file, subprocess, etc.)

```csharp
services.AddResiliencePipeline("file-ops", builder =>
{
    builder
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder()
                .Handle<IOException>()
                .Handle<UnauthorizedAccessException>(),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromSeconds(2)
        })
        .AddTimeout(TimeSpan.FromSeconds(30));
});

// Resolve and use
public class FileProcessor(ResiliencePipelineProvider<string> pipelines)
{
    public async Task ProcessAsync(string path, CancellationToken ct)
    {
        var pipeline = pipelines.GetPipeline("file-ops");
        await pipeline.ExecuteAsync(async token =>
        {
            await File.WriteAllTextAsync(path, "...", token);
        }, ct);
    }
}
```

---

## Hard Rules (summary)

1. **Never use Polly v7 `Policy` / `WrapAsync`.** Always use `ResiliencePipelineBuilder` (Polly v8).
2. **Only retry idempotent operations.** POST without an idempotency key must NOT be retried automatically.
3. **Always catch `BrokenCircuitException` and `TimeoutRejectedException`** and convert to a domain `Result.Failure`.
4. **Prefer `AddStandardResilienceHandler()`** for straightforward HTTP clients. Only reach for `AddResilienceHandler` when you need to deviate from the defaults.
5. **Strategy order is outer→inner.** Add Fallback first, Timeout last in a combined pipeline.
