using System.Diagnostics;
using System.Globalization;
using SmartX.Api.Models;
using SmartX.Api.Repositories;

namespace SmartX.Api.Services;

public record SeedResult(int DevicesCreated, int DevicesSkipped, int ReadingsInserted, double ElapsedMilliseconds, IReadOnlyList<string> DeviceIds);

// backfills historical telemetry for demo devices, so the history tree can be
// shown working on a large dataset
// it creates devices SEED-001, SEED-002 and so on, and skips any that already exist 
// live readings still go through POST /telemetry, this only
// fills in the past
public class TelemetrySeeder
{
    private const int MaxTotalReadings = 500_000;
    private const int TimelineEntries = 500;
    private static readonly string[] Locations =
    {
        "Facility A/Zone 1/Sub-Zone A",
        "Facility A/Zone 1/Sub-Zone B",
        "Facility A/Zone 2/Sub-Zone C"
    };
    private static readonly SensorCategory[] Categories =
    {
        SensorCategory.Environmental, 
        SensorCategory.PowerConsumption, 
        SensorCategory.Actuator
    };

    private readonly ISensorRepository _sensors;
    private readonly LiveDeviceRegistry _registry;
    private readonly TelemetryHistoryIndex _history;
    private readonly SortedTelemetryLog _timeline;
    private readonly MeshTopologyService _mesh;

    public TelemetrySeeder(ISensorRepository sensors, LiveDeviceRegistry registry,
        TelemetryHistoryIndex history, SortedTelemetryLog timeline, MeshTopologyService mesh)
    {
        _sensors = sensors;
        _registry = registry;
        _history = history;
        _timeline = timeline;
        _mesh = mesh;
    }

    public SeedResult Seed(int devices, int readingsPerDevice, int hours)
    {
        devices = Math.Clamp(devices, 1, 50);
        readingsPerDevice = Math.Clamp(readingsPerDevice, 1, MaxTotalReadings / devices);
        hours = Math.Clamp(hours, 1, 24 * 30);

        var started = Stopwatch.GetTimestamp();
        var begin = DateTime.UtcNow.AddHours(-hours);
        var stepTicks = Math.Max(1, TimeSpan.FromHours(hours).Ticks / readingsPerDevice);

        var created = new List<string>();
        var skipped = 0;
        var inserted = 0;

        for (var i = 0; i < devices; i++)
        {
            var deviceId = $"SEED-{i + 1:000}";

            // assign a category and location to each device
            var category = Categories[i % Categories.Length];
            var location = Locations[(i / Categories.Length) % Locations.Length];

            if (_sensors.GetById(deviceId) is not null)
            {
                skipped++;
                continue;
            }

            var profile = new SensorProfile
            {
                DeviceId = deviceId,
                Location = location,
                Category = category
            };

            _sensors.Add(profile);
            _registry.Register(profile);
            _mesh.AddDevice(profile);

            var random = new Random(i + 1); // fixed seed, so seeding is repeatable

            for (var j = 0; j < readingsPerDevice; j++)
            {
                var timestamp = begin.AddTicks(stepTicks * j);
                var (value, display) = GenerateReading(category, i, j, random);

                _history.Add(deviceId, new TelemetryLogEntry(timestamp, value, display));

                // also fills the recent-timeline structure, so the history panel is not empty
                if (j >= readingsPerDevice - TimelineEntries)
                {
                    _timeline.Append(deviceId, timestamp, value, display);
                }
            }

            inserted += readingsPerDevice;
            created.Add(deviceId);
        }

        return new SeedResult(
            created.Count,
            skipped,
            inserted,
            Math.Round(Stopwatch.GetElapsedTime(started).TotalMilliseconds, 1),
            created
        );
    }
    private static (double Value, string Display) GenerateReading(SensorCategory category, int device, int index, Random random)
    {
        switch (category)
        {
            case SensorCategory.PowerConsumption:
                {
                    var watts = Math.Round(Math.Clamp(900 + 700 * Math.Sin(index / 300.0 + device) + random.NextDouble() * 100, 0, 2000));
                    return (watts, $"{watts.ToString(CultureInfo.InvariantCulture)}W");
                }
            case SensorCategory.Actuator:
                {
                    var on = (index / 50) % 2 == 0;
                    return (on ? 1 : 0, on ? "true" : "false");
                }
            default:
                {
                    var percent = Math.Round(Math.Clamp(50 + 30 * Math.Sin(index / 200.0 + device) + random.NextDouble() * 10, 0, 100), 1);
                    return (percent, $"{percent.ToString("0.0", CultureInfo.InvariantCulture)}%");
                }
        }
    }
}
