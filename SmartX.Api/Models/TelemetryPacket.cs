namespace SmartX.Api.Models;

//generic wrapper class for one telemetry value from any sensor
// handles different data types through one shared type, so that 
// there is no need for a class per data type
// Source: Microsoft (n.d.) Generic classes and methods. Available at:
// https://learn.microsoft.com/en-us/dotnet/csharp/generics [Accessed: 10 September 2026]
public class TelemetryPacket<T> : ITelemetryPacket where T : struct
{
    public string DeviceId { get; }
    public T Value { get; }
    public string Unit { get; }
    public DateTime Timestamp { get; }

    public TelemetryPacket(string deviceId, T value, string unit)
    {
        DeviceId = deviceId;
        Value = value;
        Unit = unit;
        Timestamp = DateTime.UtcNow;
    }

    public string DisplayValue => Value.ToString() ?? string.Empty;

    public override string ToString() => $"[{Timestamp:HH:mm:ss}] {DeviceId}: {Value}{Unit}";
}

