using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace App.Template.IntegrationTests;

/// <summary>Keeps every log event the API writes, so tests can check the canonical log line of a request.</summary>
public sealed class CapturedLogs : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

    /// <summary>
    /// Waits for the canonical log line of the request to <paramref name="requestPath"/>.
    /// The line is written after the response is sent, so it can arrive a moment after the client has it.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, object?>> RequestLineAsync(string requestPath, CancellationToken ct)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        while (true)
        {
            LogEvent? line = _events.FirstOrDefault(e =>
                e.Properties.TryGetValue("RequestPath", out LogEventPropertyValue? path) &&
                path is ScalarValue { Value: string value } &&
                value == requestPath &&
                e.Properties.ContainsKey("StatusCode"));

            if (line is not null)
            {
                return line.Properties.ToDictionary(p => p.Key, p => (p.Value as ScalarValue)?.Value);
            }

            if (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
            {
                string seen = string.Join(", ", _events
                    .Where(e => e.Properties.ContainsKey("StatusCode"))
                    .Select(e => e.Properties.TryGetValue("RequestPath", out LogEventPropertyValue? p) ? p.ToString() : "?"));
                throw new TimeoutException($"No canonical log line for {requestPath}. Lines written: {seen}");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);
        }
    }
}
