namespace SmartX.Api.Models;

// one reading waiting in the standard FIFO queue
// the category travels with it so the processor can parse RawValue exactly as the factory does
public record QueuedTelemetry(string DeviceId, SensorCategory Category, string RawValue, DateTime ReceivedAt);