using SmartX.Api.Factories;
using SmartX.Api.Models;

namespace SmartX.Api.Services;

// processes incoming telemetry in the background
// handles critical alerts first, then processes up to 25 standard readings per cycle
// checks for new critical alerts between readings and monitors device connections
// Source: Microsoft (n.d.) Background tasks with hosted services in ASP.NET Core. Available at:
// https://learn.microsoft.com/en-us/aspnet/core/fundamentals/host/hosted-services
// [Accessed: 13 October 2026]
public class TelemetryProcessor : BackgroundService
{
    // devices are considered disconnected after 10 seconds without a reading
    private static readonly TimeSpan DisconnectTimeout = TimeSpan.FromSeconds(10);

    // limits disconnection checks to once per second
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(1);

    // maximum number of standard readings processed per cycle
    private const int StandardBatchSize = 25;

    // queues for standard readings and critical alerts
    private readonly TelemetryIngestionQueue _standardQueue;
    private readonly CriticalAlertQueue _criticalQueue;

    // services for tracking device states, readings, and errors
    private readonly LiveDeviceRegistry _registry;
    private readonly SortedTelemetryLog _log;
    private readonly ActiveErrorTracker _errors;
    private readonly AlertLog _alertLog;

    // stores readings for batch processing and rolling calculations
    private readonly TelemetryBatchStore _batchStore;
    private readonly SensorWindowRegistry _windows;

    // records processing errors and important device events
    private readonly ILogger<TelemetryProcessor> _logger;

    // tracks when the last disconnection scan was performed
    private DateTime _lastScan = DateTime.MinValue;

    private readonly PredictiveActionEngine _engine;
    private readonly ProcessingGate _gate;
    private readonly TelemetryHistoryIndex _history;

    public TelemetryProcessor(
        TelemetryIngestionQueue standardQueue,
        CriticalAlertQueue criticalQueue,
        LiveDeviceRegistry registry,
        SortedTelemetryLog log,
        ActiveErrorTracker errors,
        AlertLog alertLog,
        TelemetryBatchStore batchStore,
        SensorWindowRegistry windows,
        PredictiveActionEngine engine,
        ProcessingGate gate,
        TelemetryHistoryIndex history,
        ILogger<TelemetryProcessor> logger)
    {
        _standardQueue = standardQueue;
        _criticalQueue = criticalQueue;
        _registry = registry;
        _log = log;
        _errors = errors;
        _alertLog = alertLog;
        _batchStore = batchStore;
        _windows = windows;
        _engine = engine;
        _gate = gate;
        _logger = logger;
        _history = history;
    }

    // continuously processes telemetry until the application stops
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                RunCycle();
            }
            catch (Exception ex)
            {
                // logs processing errors without stopping the background service
                _logger.LogError(ex, "Telemetry processing cycle failed");
            }

            // waits before starting the next processing cycle
            try { await Task.Delay(100, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    // processes critical alerts first, followed by a batch of standard readings
    private void RunCycle()
    {
        if (_gate.IsPaused) return; // leaves readings queued; its a testing switch for observing queue depth and priority ordering

        DrainCriticalAlerts();

        for (var i = 0; i < StandardBatchSize && _standardQueue.TryDequeue(out var item); i++)
        {
            ProcessStandard(item);

            // checks for urgent alerts before processing the next reading
            DrainCriticalAlerts();
        }

        // checks whether any devices have stopped sending readings
        ScanForDisconnects();
    }

    // processes all waiting critical alerts in severity order
    private void DrainCriticalAlerts()
    {
        while (_criticalQueue.TryDequeue(out var alert))
        {
            // only records the alert if the incident has not already been raised
            var isCurrent = ApplyReading(alert.DeviceId, alert.Category, alert.RawValue, alert.RaisedAt, isCritical: true);

            // a late critical reading stays in history but cannot raise a fault
            // that a newer reading has already moved past
            if (!isCurrent) continue;

            if (_errors.TryRaise(alert.DeviceId, ErrorKinds.CriticalReading))
            {
                _alertLog.Add(alert);
                _engine.RecordTrigger(alert);
                _logger.LogWarning("CRITICAL (severity {Severity}) {DeviceId}: {Reason}",
                    alert.Severity, alert.DeviceId, alert.Reason);
            }
        }
    }

    // processes a standard reading and clears any previous critical error
    private void ProcessStandard(QueuedTelemetry item)
    {
        // only a current reading can end an incident, a late one must not clear a newer fault
        if (ApplyReading(item.DeviceId, item.Category, item.RawValue, item.ReceivedAt, isCritical: false))
        {
            _errors.Clear(item.DeviceId, ErrorKinds.CriticalReading);
        }
    }

    // always records the reading in history
    // the device's current state, the rolling window and the fault state
    // only change when the reading is newer than what the device already shows
    // returns false for a late reading
    private bool ApplyReading(string deviceId, SensorCategory category, string rawValue, DateTime timestamp, bool isCritical)
    {
        var packet = TelemetryPacketFactory.Create(category, deviceId, rawValue);
        TelemetryValueParser.TryParseNumeric(rawValue, out var numeric);
        var display = $"{packet.DisplayValue}{packet.Unit}";

        // history keeps every reading in timestamp order, even a late one
        _log.Append(deviceId, timestamp, numeric, display);
        _history.Add(deviceId, new TelemetryLogEntry(timestamp, numeric, display));
        _batchStore.AppendReading(numeric);

        if (!_registry.TryApplyReading(deviceId, timestamp, numeric, display, isCritical))
        {
            _logger.LogInformation("Late reading for {DeviceId} kept in history only", deviceId);
            return false;
        }

        _windows.GetOrCreate(deviceId).Add(numeric);

        // a current reading proves the node is back
        if (_errors.Clear(deviceId, ErrorKinds.Disconnected))
        {
            _logger.LogInformation("{DeviceId} reconnected", deviceId);
        }

        return true;
    }
    // checks for devices that have not sent readings within the timeout period
    private void ScanForDisconnects()
    {
        var now = DateTime.UtcNow;

        // skips the scan if less than one second has passed
        if (now - _lastScan < ScanInterval) return;
        _lastScan = now;

        foreach (var device in _registry.Snapshot())
        {
            // skips devices that have never sent a reading
            if (device.LastSeen is not DateTime lastSeen) continue;

            // skips devices that are still within the allowed timeout
            if (now - lastSeen <= DisconnectTimeout) continue;

            // marks the device as offline and updates its alert status
            _registry.Update(device.DeviceId, d => d with { IsOnline = false, HasActiveAlert = true });

            // only creates an alert when the disconnection is first detected
            if (_errors.TryRaise(device.DeviceId, ErrorKinds.Disconnected))
            {
                var disconnect = new TelemetryAlert(
                    device.DeviceId, device.Category, ErrorKinds.Disconnected,
                    $"No telemetry for {DisconnectTimeout.TotalSeconds:0} seconds",
                    6, string.Empty, null, now);

                _alertLog.Add(disconnect);
                _engine.RecordTrigger(disconnect);

                _logger.LogWarning("DISCONNECTED {DeviceId}", device.DeviceId);
            }
        }
    }
}