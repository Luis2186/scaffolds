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
    /// Waits for the canonical log lines of the requests to <paramref name="requestPath"/> and returns their fields.
    /// The line is written after the response is sent, so it can arrive a moment after the client has it.
    /// </summary>
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> RequestLinesAsync(string requestPath, CancellationToken ct)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        TimeSpan limit = TimeSpan.FromSeconds(10);
        timeout.CancelAfter(limit);

        TimeSpan pause = TimeSpan.FromMilliseconds(20);

        while (true)
        {
            List<LogEvent> lines = [.. _events.Where(e => IsRequestLine(e) && Path(e) == requestPath)];
            if (lines.Count > 0)
            {
                return [.. lines.Select(e => e.Properties.ToDictionary(p => p.Key, p => (p.Value as ScalarValue)?.Value))];
            }

            try
            {
                await Task.Delay(pause, timeout.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                IEnumerable<string?> paths = _events.Where(IsRequestLine).Select(Path);
                string written = string.Join(", ", paths);
                throw new TimeoutException($"No canonical log line for {requestPath}. Lines written for: {written}");
            }
        }
    }

    private static bool IsRequestLine(LogEvent e) => e.Properties.ContainsKey("StatusCode");

    private static string? Path(LogEvent e) =>
        e.Properties.TryGetValue("RequestPath", out LogEventPropertyValue? path) ? (path as ScalarValue)?.Value as string : null;
}
