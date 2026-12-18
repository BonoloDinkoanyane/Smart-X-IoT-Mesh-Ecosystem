using System.Diagnostics.CodeAnalysis;
using SmartX.Api.Models;

namespace SmartX.Api.Services;

//priority queue for critical alerts, which bypasses the standard FIFO queue
// alerts with higher severity are processed first, while alerts with
// the same severity are processed in the order they arrived
// Source: Microsoft (n.d.) PriorityQueue<TElement,TPriority> Class. Available at:
// https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.priorityqueue-2
// [Accessed: 13 October 2026]
public class CriticalAlertQueue
{
    // PriorityQueue processes smaller priorities first, so the comparer
    // reverses this to process higher severity alerts first
    // arrival order is used when two alerts have the same severity
    private readonly PriorityQueue<TelemetryAlert, (int Severity, long Order)> _queue =
        new(Comparer<(int Severity, long Order)>.Create((a, b) =>
            a.Severity != b.Severity
                ? b.Severity.CompareTo(a.Severity)
                : a.Order.CompareTo(b.Order)));

    private readonly object _lock = new();
    private long _nextOrder;

    public int Count
    {
        get { lock (_lock) { return _queue.Count; } }
    }

    public void Enqueue(TelemetryAlert alert)
    {
        lock (_lock) { _queue.Enqueue(alert, (alert.Severity, _nextOrder++)); }
    }

    public bool TryDequeue([MaybeNullWhen(false)] out TelemetryAlert alert)
    {
        lock (_lock) { return _queue.TryDequeue(out alert, out _); }
    }
}