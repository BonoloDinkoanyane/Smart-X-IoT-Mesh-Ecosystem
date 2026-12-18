using System.Diagnostics.CodeAnalysis;
using SmartX.Api.Models;

namespace SmartX.Api.Services;

// FIFO buffer for readings hitting POST /telemetry
// the endpoint only enqueues and returns, a background processor dequeues later, so a
// burst of requests never blocks on storage work
// Source: Microsoft (n.d.) Queue<T> Class. Available at:
// https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.queue-1
// [Accessed: 13 October 2026]
public class TelemetryIngestionQueue
{
    // Queue is not thread-safe, so a lock prevents multiple threads
    // from accessing or modifying the queue at the same time
    private readonly Queue<QueuedTelemetry> _queue = new();
    private readonly object _lock = new();

    public int Count
    {
        get { lock (_lock) { return _queue.Count; } }
    }

    public void Enqueue(QueuedTelemetry item)
    {
        lock (_lock) { _queue.Enqueue(item); }
    }

    public bool TryDequeue([MaybeNullWhen(false)] out QueuedTelemetry item)
    {
        lock (_lock) { return _queue.TryDequeue(out item); }
    }
}