namespace SmartX.Api.Models;

// a critical event
public record TelemetryAlert(
    string DeviceId,
    SensorCategory Category,
    string Kind,
    string Reason,
    int Severity,
    string RawValue,
    double? Value,
    DateTime RaisedAt);