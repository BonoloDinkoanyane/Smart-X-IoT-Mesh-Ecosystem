using System.Diagnostics;
using SmartX.Api.Collections;

namespace SmartX.Api.Services;

public record HistoryQueryResult(
    string DeviceId,
    DateTime From,
    DateTime To,
    int Matched,
    double? Min,
    double? Max,
    double? Average,
    IReadOnlyList<TelemetryLogEntry> Entries,
    int NodesVisited,
    double ElapsedMicroseconds,
    int TreeHeight,
    int TotalReadings);

public record HistoryTreeStats(string DeviceId, int Readings, int Height, int MaxHeightBound, long Rotations);

// full telemetry history of every device, one AVL tree per device keyed by timestamp
// the tree is not thread-safe, so every access goes through one lock
// Microsoft (n.d.) Stopwatch.GetElapsedTime Method.
// Available at: https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.stopwatch.getelapsedtime
// [Accessed: 12 November 2026]
public class TelemetryHistoryIndex
{
    private readonly Dictionary<string, AvlTree<DateTime, TelemetryLogEntry>> _trees = new();
    private readonly object _lock = new();

    public void Add(string deviceId, TelemetryLogEntry entry)
    {
        lock (_lock)
        {
            if (!_trees.TryGetValue(deviceId, out var tree))
            {
                tree = new AvlTree<DateTime, TelemetryLogEntry>();
                _trees[deviceId] = tree;
            }

            tree.Insert(entry.Timestamp, entry);
        }
    }

    // readings for one device between rangeStart and rangeEnd inclusive
    // ythe summary covers every match, Entries holds only the first few.
    // the result also reports how many nodes were examined and how long it took
    public HistoryQueryResult Query(string deviceId, DateTime rangeStart, DateTime rangeEnd, int limit)
    {
        var started = Stopwatch.GetTimestamp();
        RangeQueryResult<TelemetryLogEntry> found;
        int height;
        int total;

        lock (_lock)
        {
            if (_trees.TryGetValue(deviceId, out var tree))
            {
                found = tree.RangeQuery(rangeStart, rangeEnd);
                height = tree.Height;
                total = tree.Count;
            }
            else
            {
                found = new RangeQueryResult<TelemetryLogEntry>(Array.Empty<TelemetryLogEntry>(), 0);
                height = 0;
                total = 0;
            }
        }

        var elapsed = Stopwatch.GetElapsedTime(started);
        var items = found.Items;

        double? min = null, max = null, average = null;
        if (items.Count > 0)
        {
            min = items.Min(e => e.Value);
            max = items.Max(e => e.Value);
            average = Math.Round(items.Average(e => e.Value), 2);
        }

        return new HistoryQueryResult(
            deviceId, rangeStart, rangeEnd, items.Count, min, max, average,
            items.Take(limit).ToList(),
            found.NodesVisited, Math.Round(elapsed.TotalMicroseconds, 1), height, total);
    }

    public IReadOnlyList<HistoryTreeStats> GetOverview()
    {
        lock (_lock)
        {
            return _trees
                .Select(t => new HistoryTreeStats(
                    t.Key, t.Value.Count, t.Value.Height,
                    AvlTree<DateTime, TelemetryLogEntry>.MaxHeightFor(t.Value.Count), t.Value.Rotations))
                .OrderBy(s => s.DeviceId, StringComparer.Ordinal)
                .ToList();
        }
    }
}
