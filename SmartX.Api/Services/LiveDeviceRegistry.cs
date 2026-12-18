using System.Diagnostics.CodeAnalysis;
using SmartX.Api.Models;

namespace SmartX.Api.Services;

// stores the live state of registered devices using their unique device IDs
// a dictionary allows quick lookups without searching through every device 
// Kept apart from ISensorRepository because
// this stores changing device states rather than registration data
// Source: Microsoft (n.d.) Dictionary<TKey,TValue> Class. Available at:
// https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.dictionary-2
// [Accessed: 13 October 2026]
public class LiveDeviceRegistry
{
    // stores each device's current state using its device ID as the key
    private readonly Dictionary<string, DeviceState> _devices = new();

    // prevents multiple threads from accessing the dictionary at the same time
    private readonly object _lock = new();

    private long _staleReadingsRejected;

    public long StaleReadingsRejected
    {
        get { lock (_lock) { return _staleReadingsRejected; } }
    }

    public void Register(SensorProfile profile)
    {
        lock (_lock)
        {
            _devices.TryAdd(profile.DeviceId, new DeviceState(
                profile.DeviceId, profile.Category,
                IsOnline: false, LastSeen: null, LastValue: null,
                LastDisplayValue: null, OverrideState: false, HasActiveAlert: false));
        }
    }

    // finds a device by its ID without searching through the entire collection
    public bool TryGet(string deviceId, [MaybeNullWhen(false)] out DeviceState state)
    {
        lock (_lock) { return _devices.TryGetValue(deviceId, out state); }
    }

    // updates a device's state if it exists in the registry
    public void Update(string deviceId, Func<DeviceState, DeviceState> change)
    {
        lock (_lock)
        {
            if (_devices.TryGetValue(deviceId, out var current))
            {
                _devices[deviceId] = change(current);
            }
        }
    }

    // reads the previous override state and updates it under the same lock
    // this prevents simultaneous commands from using an outdated state
    public bool TrySetOverrideState(string deviceId, bool newState, out bool previousState)
    {
        lock (_lock)
        {
            previousState = false;
            if (!_devices.TryGetValue(deviceId, out var device)) return false;

            previousState = device.OverrideState;
            _devices[deviceId] = device with { OverrideState = newState };
            return true;
        }
    }

    // applies a reading to the device's current state only if it is newer than what the
    // device already shows
    // a late reading returns false and leaves the state untouched
    // the check and the write happen under one lock, so two threads cannot interleave
    public bool TryApplyReading(string deviceId, DateTime timestamp, double value, string display, bool isCritical)
    {
        lock (_lock)
        {
            if (!_devices.TryGetValue(deviceId, out var device)) return false;

            if (device.LastSeen is DateTime lastSeen && timestamp < lastSeen)
            {
                _staleReadingsRejected++;
                return false;
            }

            _devices[deviceId] = device with
            {
                IsOnline = true,
                LastSeen = timestamp,
                LastValue = value,
                LastDisplayValue = display,
                HasActiveAlert = isCritical
            };

            return true;
        }
    }

    // returns a copy of all current device states without changing the registry
    public IReadOnlyList<DeviceState> Snapshot()
    {
        lock (_lock) { return _devices.Values.ToList(); }
    }
}