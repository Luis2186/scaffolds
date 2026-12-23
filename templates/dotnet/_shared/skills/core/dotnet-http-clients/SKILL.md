---
name: dotnet-http-clients
description: "Trigger: HttpClient, IHttpClientFactory, typed client, outgoing HTTP call, retry, timeout, circuit breaker, hedging, resilience handler, external API. Typed HttpClient with standard resilience for .NET."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Activation Contract

- Calling another HTTP service from the API (payment, email, partner, other internal service).
- Adding or tuning retry, timeout, circuit breaker or hedging on an outgoing call.
- Fixing socket exhaustion, stale DNS, duplicated charges after a retry, or flaky external tests.

## Hard Rules

- Never `new HttpClient()` per call or per request. Register a typed client: `AddHttpClient<TClient, TImplementation>()`; the typed client is transient or scoped, so never inject it into a singleton.
- Configure `BaseAddress`, headers and timeouts in the registration, from validated options (`ValidateOnStart`); no URL literals in call sites.
- Exactly one resilience handler per client: `AddStandardResilienceHandler`. Never stack it with a hand-made Polly handler on the same client, and never add a second retry layer in the calling code.
- Retries apply to every method by default: call `options.Retry.DisableForUnsafeHttpMethods()` on any client that sends POST, PUT, PATCH or DELETE. Retry a write only with an idempotency key the other side honors.
- Hedging (`AddStandardHedgingHandler`) only for idempotent, latency-sensitive reads.
- Timeouts fail with `TimeoutRejectedException` (Polly), not `TimeoutException`; an open circuit throws `BrokenCircuitException`. Map both to a `Result` error in the client, never leak them to endpoints.
- The client returns `Result<T>`; it calls `EnsureSuccessStatusCode` or reads the status itself, never ignores it.
- Pass the `CancellationToken` to `SendAsync`, `GetFromJsonAsync` and `ReadFromJsonAsync`.
- Outgoing URLs built from user input go through the SSRF checks of `dotnet-security`. Secrets come from configuration, never from code.
- Follow project conventions: explicit types, no call as an argument of another call, `TimeProvider` for time.

## Decision Gates

| Need | Action |
|---|---|
| Call one external API | Typed client + standard handler |
| Client sends writes | `DisableForUnsafeHttpMethods()`, idempotency key |
| Slow dependency, p99 matters, reads | Standard hedging handler instead of standard resilience |
| All clients need the same defaults | `ConfigureHttpClientDefaults` once; override per client |
| Custom handler logic (auth header, logging) | `DelegatingHandler` registered with `AddHttpMessageHandler` |
| Non-HTTP unreliable I/O | `AddResiliencePipeline` in `dotnet-patterns` |
| Tests | WireMock, see `dotnet-testing`; never the real service |

## Execution Steps

1. Create an options class (`PaymentsOptions`: `BaseAddress`, timeout) bound and validated at startup.
2. Write the typed client with an interface owned by the consumer; map statuses to `Result`.
3. Register per `references/typed-clients.md` with the resilience handler and the unsafe-method rule.
4. Set non-default resilience numbers only with a reason, per `references/resilience.md`.
5. Test success, 5xx then success (retry), 429, timeout and a malformed body against WireMock.

## Output Contract

- Options, interface, typed client, registration with one resilience handler.
- The statement of which methods are retried and the idempotency key for writes.
- Tests for each outcome listed above.

## References

- `references/typed-clients.md`: registration, client code, defaults, options validation.
- `references/resilience.md`: standard pipeline values, tuning, hedging, exceptions, testing resilience.
