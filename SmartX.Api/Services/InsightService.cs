using SmartX.Api.Models;

namespace SmartX.Api.Services;

// combines learned recommendations with live device health checks and
// ranks the results so the dashboard shows the most important insights first
// Source: Microsoft (n.d.) PriorityQueue<TElement,TPriority> Class. Available at:
// https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.priorityqueue-2
// [Accessed: 18 October 2026]
public class InsightService
{
    private const int MaxInsights = 12;
    private const int UnstableAlertCount = 3;
    private const int TrendSamples = 5;
    private static readonly TimeSpan UnstableWindow = TimeSpan.FromMinutes(2);

    private readonly PredictiveActionEngine _engine;
    private readonly LiveDeviceRegistry _registry;
    private readonly SensorWindowRegistry _windows;
    private readonly AlertLog _alertLog;

    public InsightService(PredictiveActionEngine engine, LiveDeviceRegistry registry,
        SensorWindowRegistry windows, AlertLog alertLog)
    {
        _engine = engine;
        _registry = registry;
        _windows = windows;
        _alertLog = alertLog;
    }

    public IReadOnlyList<Insight> GetInsights()
    {
        var all = new List<Insight>();
        all.AddRange(_engine.GetSuggestedActions());
        all.AddRange(FindProblemDevices());
        return RankTop(all, MaxInsights);
    }

    private List<Insight> FindProblemDevices()
    {
        var found = new List<Insight>();
        var now = DateTime.UtcNow;

        // counts how many alerts each device raised in the last two minutes
        var recentAlerts = new Dictionary<string, int>();
        foreach (var alert in _alertLog.Snapshot())
        {
            if (now - alert.RaisedAt > UnstableWindow) continue;
            recentAlerts[alert.DeviceId] = recentAlerts.GetValueOrDefault(alert.DeviceId) + 1;
        }

        foreach (var device in _registry.Snapshot())
        {
            if (device.LastSeen is null) continue; // skip devices without any readings

            if (!device.IsOnline)
            {
                found.Add(new Insight(InsightTypes.Disconnected, device.DeviceId,
                    $"{device.DeviceId} is disconnected",
                    $"Last reading {FormatAge(now - device.LastSeen.Value)} ago.", 70, null));
            }
            else if (device.HasActiveAlert)
            {
                found.Add(new Insight(InsightTypes.Critical, device.DeviceId,
                    $"{device.DeviceId} is outside its safe range",
                    $"Latest reading {device.LastDisplayValue}.", 95, null));
            }
            else if (IsApproachingLimit(device, out var average))
            {
                found.Add(new Insight(InsightTypes.ApproachingLimit, device.DeviceId,
                    $"{device.DeviceId} is trending toward its limit",
                    $"Recent average {average:0.#} and rising.", 60, null));
            }

            // flags devices that repeatedly raise alerts within the time window
            if (recentAlerts.TryGetValue(device.DeviceId, out var alertCount) && alertCount >= UnstableAlertCount)
            {
                found.Add(new Insight(InsightTypes.Unstable, device.DeviceId,
                    $"{device.DeviceId} keeps raising alerts",
                    $"{alertCount} alerts in the last {UnstableWindow.TotalMinutes:0} minutes.", 50, null));
            }
        }

        return found;
    }

    // compares two batches of readings to detect a rising average
    // that has reached the sensor's warning threshold
    private bool IsApproachingLimit(DeviceState device, out double average)
    {
        average = 0;

        if (!AlertRules.TryGetWarningLevel(device.Category, out var warningLevel)) return false;
        if (!_windows.TryGet(device.DeviceId, out var window)) return false;

        var recent = window.Recent(TrendSamples * 2);
        if (recent.Length < TrendSamples * 2) return false; // requires enough readings to compare

        var earlier = recent.Take(TrendSamples).Average();
        average = recent.Skip(TrendSamples).Average();

        return average >= warningLevel && average > earlier;
    }

    // uses a priority queue to return the highest-ranked insights first
    // device IDs keep the ordering consistent when priorities match
    private static List<Insight> RankTop(List<Insight> insights, int count)
    {
        var queue = new PriorityQueue<Insight, (int Priority, string DeviceId)>(
            Comparer<(int Priority, string DeviceId)>.Create((a, b) =>
                a.Priority != b.Priority
                    ? b.Priority.CompareTo(a.Priority)
                    : string.CompareOrdinal(a.DeviceId, b.DeviceId)));

        foreach (var insight in insights)
        {
            queue.Enqueue(insight, (insight.Priority, insight.DeviceId));
        }

        var top = new List<Insight>();
        while (top.Count < count && queue.TryDequeue(out var next, out _))
        {
            top.Add(next);
        }

        return top;
    }

    // formats the time since a device's last reading in minutes or seconds
    private static string FormatAge(TimeSpan age) =>
        age.TotalMinutes >= 1 ? $"{age.TotalMinutes:0} min" : $"{age.TotalSeconds:0} s";
}