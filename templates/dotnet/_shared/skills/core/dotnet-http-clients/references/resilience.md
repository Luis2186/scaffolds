# Resilience for HTTP clients

Sources (read 2026-12): learn.microsoft.com/dotnet/core/resilience/http-resilience; devblogs.microsoft.com/dotnet (Polly v8 integration). Re-check the numbers there before changing them.

## Standard pipeline, outer to inner

| Strategy | Default |
|---|---|
| Rate limiter | 1000 concurrent requests |
| Total request timeout | 30 s (covers all retries) |
| Retry | 3 attempts, exponential backoff with jitter, 2 s base |
| Circuit breaker | 10% failure ratio, minimum throughput 100, 30 s sampling, 5 s break |
| Attempt timeout | 10 s per try |

Handled outcomes: HTTP 5xx, 408, 429, `HttpRequestException`, `TimeoutRejectedException`.

## Tuning

```csharp
payments.AddStandardResilienceHandler(options =>
{
    options.Retry.DisableForUnsafeHttpMethods();
    options.Retry.MaxRetryAttempts = 2;
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
});
```

- Keep `TotalRequestTimeout` greater than `AttemptTimeout` times attempts, or the validator fails at startup.
- The circuit breaker sampling duration must be at least twice the attempt timeout.
- A caller-facing deadline (request timeout of your own endpoint) must be longer than the total timeout, or the caller gives up first and the retries keep working for nobody.
- Never retry on 4xx other than 408 and 429. Do not retry 401: refresh the token in a handler instead.

## Hedging

`AddStandardHedgingHandler()` sends a parallel attempt when the first is slow. It multiplies the load on the dependency and duplicates writes. Use it only for idempotent reads with a measured tail latency, and give it routing for a second endpoint when one exists.

## Observability

The handler emits `Polly` metrics and `ILogger` events for retries and breaker state. Surface them through the OpenTelemetry setup of `dotnet-logging`; alert on a circuit that stays open, not on single retries.

## Testing

- WireMock (`dotnet-testing`, `references/external-api-mocking.md`): scenario "fail twice, then succeed" proves the retry; a delayed response proves the timeout.
- Shorten delays in tests through the options (`Retry.Delay`, timeouts) from test configuration; never `Task.Delay` in the test.
- Assert on the `Result` the client returns, and on the number of requests WireMock received (a POST without idempotency key must be received once).
