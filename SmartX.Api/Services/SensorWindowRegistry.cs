using SmartX.Api.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace SmartX.Api.Services;

// Keeps one RollingReadingWindow per sensor, created on first reading and
// reused after that, so each sensor's recent history is tracked
// independently
public class SensorWindowRegistry
{
    private readonly ConcurrentDictionary<string, RollingReadingWindow> _windows = new();
    private const int WindowCapacity = 20;

    public RollingReadingWindow GetOrCreate(string deviceId) =>
        _windows.GetOrAdd(deviceId, _ => new RollingReadingWindow(WindowCapacity));

    public bool TryGet(string deviceId, [MaybeNullWhen(false)] out RollingReadingWindow window) =>
    _windows.TryGetValue(deviceId, out window);
}
