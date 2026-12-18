namespace SmartX.Api.Models;

// this dto is the shape of an incoming telemetry POST body. RawValue stays a string because
// the factory decides what primitive type it parses into,
// based on the sensor's registered category
public record TelemetryIngestRequest(string DeviceId, string RawValue);
