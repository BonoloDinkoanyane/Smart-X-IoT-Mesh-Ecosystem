using SmartX.Api.Models;
using System.Collections.Concurrent;

namespace SmartX.Api.Repositories;

public class InMemorySensorRepository : ISensorRepository
{
    // ConcurrentDictionary because simulated devices can register/push concurrently
    private readonly ConcurrentDictionary<string, SensorProfile> _sensors = new();

    public void Add(SensorProfile profile) => _sensors[profile.DeviceId] = profile;

    public SensorProfile? GetById(string deviceId) =>
        _sensors.TryGetValue(deviceId, out var profile) ? profile : null;

    public IEnumerable<SensorProfile> GetAll() => _sensors.Values;

    public bool Remove(string deviceId) => _sensors.TryRemove(deviceId, out _);
}
