namespace SmartX.Api.Services;

// stores a telemetry reading with its timestamp, value, and display text
public record TelemetryLogEntry(DateTime Timestamp, double Value, string Display);

// stores each device's telemetry history in timestamp order
// limits each device to 500 entries to prevent memory usage from growing indefinitely
// Source: Microsoft (n.d.) SortedDictionary<TKey,TValue> Class. Available at:
// https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.sorteddictionary-2
// [Accessed: 13 October 2026]
public class SortedTelemetryLog
{
    private const int MaxEntriesPerDevice = 500;

    // maps each device ID to its timestamp-sorted telemetry history
    private readonly Dictionary<string, SortedDictionary<DateTime, TelemetryLogEntry>> _logs = new();

    // prevents multiple threads from accessing the logs at the same time
    private readonly object _lock = new();

    public void Append(string deviceId, DateTime timestamp, double value, string display)
    {
        lock (_lock)
        {
            // creates a history for the device if one does not exist
            if (!_logs.TryGetValue(deviceId, out var log))
            {
                log = new SortedDictionary<DateTime, TelemetryLogEntry>();
                _logs[deviceId] = log;
            }

            // ensures each timestamp is unique by adding one tick if needed
            while (log.ContainsKey(timestamp))
            {
                timestamp = timestamp.AddTicks(1);
            }

            // adds the reading to the history using its timestamp as the key
            log[timestamp] = new TelemetryLogEntry(timestamp, value, display);

            // removes the oldest reading when the history exceeds the limit
            if (log.Count > MaxEntriesPerDevice)
            {
                log.Remove(log.Keys.First());
            }
        }
    }

    // returns the latest requested number of readings, oldest first, for plotting
    public IReadOnlyList<TelemetryLogEntry> GetRecent(string deviceId, int count)
    {
        lock (_lock)
        {
            return _logs.TryGetValue(deviceId, out var log)
                ? log.Values.TakeLast(count).ToList()
                : new List<TelemetryLogEntry>();
        }
    }
}