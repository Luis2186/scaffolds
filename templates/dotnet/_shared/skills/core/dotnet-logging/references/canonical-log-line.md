# Canonical Log Line Reference

One summary event per unit of work, written when it ends, with every field needed to answer questions about it. The pattern comes from Stripe: https://stripe.com/blog/canonical-log-lines

## Why

- Ordinary log lines describe steps. To learn what happened to one request, you join them by trace ID, which is slow, needs complex queries, and breaks when a line is missing.
- Metrics answer only the questions chosen in advance. A canonical line answers new questions: filter and group by any field, after the fact.
- It complements traces and metrics; it does not replace them. Traces show where time went inside one request. The canonical line shows patterns across many requests.

## Required fields

Every canonical line of a project has the same base fields, with the same names:

| Field | Source | Example |
|---|---|---|
| `RequestMethod`, `RequestPath`, `StatusCode`, `Elapsed` | `UseSerilogRequestLogging` | `POST`, `/orders`, `201`, `48.3` |
| `TraceId`, `SpanId` | Serilog with ASP.NET Core activity | links the line to its trace |
| `Endpoint` | route template, set in `EnrichDiagnosticContext` | `api/v{version:apiVersion}/orders/{id:guid}` |
| `UserId` | authenticated user, or `anonymous` | `usr_123` |
| `Command` | logging decorator, when the project uses Mediator | `CreateOrder` |
| `ErrorCode` | the `code` of the problem the request answered with, only on failure | `Orders.NotFound` |

`ErrorCode` can have two writers: the code that turns an `Error` into a problem response, and a logging decorator. Both write the same `Error.Code`, and the last write wins.

Modules add their own fields, such as `ItemCount`, a database query count or a cache hit. Add them to the list in the project's conventions before using them: a renamed field breaks every saved query.

## Rules

- Write the line in a `finally`, so a failed unit of work still has one. `UseSerilogRequestLogging` already does this for HTTP.
- Writing the line must never fail the unit of work. Serilog sinks do not throw into the caller; keep it that way, and never compute a field with code that can throw.
- Group by bounded values: route templates, command names, error codes, status codes. Ids and free text are fine as fields to filter by, never as fields to group by.
- No PII, tokens or secrets in any field. The same rules as every other log line apply.
- Level: keep Serilog's default for HTTP, `Error` for an exception or a status above 499 and `Information` otherwise. A refused request is not a problem of the service: find refusals by `StatusCode` and `ErrorCode`, not by level. Outside HTTP, `Error` for an exception, `Warning` for a failed `Result`, `Information` otherwise.

## Jobs and message consumers

Outside HTTP, no middleware writes the line, and `IDiagnosticContext.Set` records nothing. Write the line yourself around the unit of work, with the outcome of its `Result` as well as its exceptions:

```csharp
internal sealed class InvoiceRunJob(ILogger<InvoiceRunJob> logger, IInvoiceRun run)
{
    public async Task ExecuteAsync(CancellationToken ct)
    {
        var fields = new Dictionary<string, object?> { ["Job"] = nameof(InvoiceRunJob) };
        var started = Stopwatch.GetTimestamp();
        var level = LogLevel.Information;
        Exception? exception = null;

        try
        {
            Result<int> result = await run.ExecuteAsync(ct);
            if (result.IsSuccess)
            {
                fields["InvoiceCount"] = result.Value;
            }
            else
            {
                fields["ErrorCode"] = result.Error.Code;
                level = LogLevel.Warning;
            }
        }
        catch (Exception thrown)
        {
            exception = thrown;
            level = LogLevel.Error;
            throw;
        }
        finally
        {
            fields["Outcome"] = level == LogLevel.Information ? "succeeded" : "failed";
            using (logger.BeginScope(fields))
            {
                logger.Log(
                    level,
                    exception,
                    "Job {Job} finished {Outcome} in {Elapsed:0.0} ms",
                    fields["Job"], fields["Outcome"], Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
        }
    }
}
```

A message consumer does the same, with `Message` (the message type) and `MessageId` in place of `Job`. When many jobs or consumers exist, move this into one wrapper or filter instead of copying it.

## Queries

With Seq, the canonical lines of HTTP are the events that have `StatusCode`:

```text
-- Requests refused by rate limiting, by user
select count(*) from stream where StatusCode = 429 group by UserId

-- Latency per endpoint, without 4xx, which return early and skew the numbers
select percentile(Elapsed, 50), percentile(Elapsed, 95), percentile(Elapsed, 99)
from stream where StatusCode < 400 or StatusCode >= 500 group by Endpoint
```

Other aggregators (Elasticsearch, Grafana Loki, CloudWatch) query the same fields with their own syntax.

## Pitfalls

- Hot log storage is expensive. Keep canonical lines longer than ordinary lines, and archive old ones to cheap storage instead of deleting them.
- 4xx responses are fast because they stop early. Exclude them when measuring latency.
- With `AddSerilog(..., preserveStaticLogger: true)`, set `options.Logger` in `UseSerilogRequestLogging` to the host's `Serilog.ILogger`. Otherwise the middleware writes to the static logger, and the line is lost.
- With the static logger (the default), stopping one host, such as a second `WebApplicationFactory` in a test, silences the others. Use `preserveStaticLogger: true` when one process runs several hosts.
- A field added only in some branches of the code looks like missing data. Set a field the same way on every path, or leave it out.
