# Typed clients

Sources (read 2026-12): learn.microsoft.com/dotnet/core/extensions/httpclient-factory, /dotnet/core/resilience/http-resilience.
Package: `Microsoft.Extensions.Http.Resilience` 10.11.1 (net10.0 build; 11.1.0 targets net11.0), nuget.org verified 2026-12-23. Add it to `Directory.Packages.props`.

## Options

```csharp
public sealed class PaymentsOptions
{
    public const string SectionName = "Payments";

    [Required]
    public required Uri BaseAddress { get; init; }

    public string ApiKeyName { get; init; } = "Payments:ApiKey";
}
```

## Registration

```csharp
services.AddOptions<PaymentsOptions>()
    .BindConfiguration(PaymentsOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

IHttpClientBuilder payments = services.AddHttpClient<IPaymentsClient, PaymentsClient>(
    (serviceProvider, client) =>
    {
        PaymentsOptions options = serviceProvider.GetRequiredService<IOptions<PaymentsOptions>>().Value;
        client.BaseAddress = options.BaseAddress;
    });

payments.AddStandardResilienceHandler(options =>
{
    // Writes are not retried unless the call carries an idempotency key.
    options.Retry.DisableForUnsafeHttpMethods();
});
```

Defaults for every client, once: `services.ConfigureHttpClientDefaults(builder => builder.AddStandardResilienceHandler());` then per-client `AddStandardResilienceHandler(...)` would add a second handler, so override with `RemoveAllResilienceHandlers()` first or configure only per client. Pick one style.

## Client

```csharp
internal sealed class PaymentsClient(HttpClient http, ILogger<PaymentsClient> logger) : IPaymentsClient
{
    public async Task<Result<ChargeResponse>> ChargeAsync(
        ChargeRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        using HttpRequestMessage message = new(HttpMethod.Post, "charges")
        {
            Content = JsonContent.Create(request),
        };
        message.Headers.Add("Idempotency-Key", idempotencyKey);

        try
        {
            using HttpResponseMessage response = await http.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Payments returned {StatusCode}", (int)response.StatusCode);
                return PaymentsErrors.Rejected;
            }

            ChargeResponse? body = await response.Content.ReadFromJsonAsync<ChargeResponse>(cancellationToken);
            return body is null ? PaymentsErrors.EmptyBody : body;
        }
        catch (Exception exception) when (exception is TimeoutRejectedException or BrokenCircuitException)
        {
            logger.LogWarning(exception, "Payments unavailable");
            return PaymentsErrors.Unavailable;
        }
    }
}
```

`TimeoutRejectedException` and `BrokenCircuitException` come from `Polly.Timeout` and `Polly.CircuitBreaker`. Adjust the `Result` and error names to the project's (`ErrorCode` is `<Entities>.<Reason>`, CONV003). `(int)response.StatusCode` is a cast, not a call.

## Rules around the client

- The relative path ("charges") is combined with `BaseAddress`; end the base path with `/`.
- The factory pools and rotates handlers (default lifetime 2 minutes), so DNS changes arrive. Do not hold a typed client in a singleton; if a singleton needs HTTP, inject `IHttpClientFactory` and create per use, or use `SocketsHttpHandler.PooledConnectionLifetime` on a static client in non-DI code.
- Auth headers: a `DelegatingHandler` (`AddHttpMessageHandler<T>()`), registered before the resilience handler so each retry is signed again.
- Large downloads: `HttpCompletionOption.ResponseHeadersRead` and stream the body; do not buffer it.
