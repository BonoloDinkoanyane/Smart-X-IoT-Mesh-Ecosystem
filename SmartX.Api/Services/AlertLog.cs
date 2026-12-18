using SmartX.Api.Models;

namespace SmartX.Api.Services;

// stores a limited history of processed alerts
// duplicate incidents are filtered out before reaching this log
// the pattern analysis feature uses these entries to identify trends
public class AlertLog
{
    private const int Capacity = 100;

    // stores the most recent processed alerts
    private readonly List<TelemetryAlert> _entries = new();
    private readonly object _lock = new();

    public void Add(TelemetryAlert alert)
    {
        lock (_lock)
        {
            // adds the new alert to the end of the log
            _entries.Add(alert);

            // removes the oldest entry when the log exceeds its capacity
            if (_entries.Count > Capacity) _entries.RemoveAt(0);
        }
    }

    // returns the stored alerts from newest to oldest
    public IReadOnlyList<TelemetryAlert> Snapshot()
    {
        lock (_lock) { return _entries.OrderByDescending(a => a.RaisedAt).ToList(); }
    }
}