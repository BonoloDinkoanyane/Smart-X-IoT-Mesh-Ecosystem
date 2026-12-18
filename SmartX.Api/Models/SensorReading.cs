namespace SmartX.Api.Models;

// Operator overloads let calling code combine readings directly instead of
// manually pulling out .Value on both sides
// Operator overload rules (public + static modifiers, parameter requirements):
// Microsoft Learn, "Operator overloading"
// https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/operators/operator-overloading
// [Accessed: 10 Spetember 2026]
public class SensorReading
{
    public string DeviceId { get; }
    public double Value { get; }
    public DateTime Timestamp { get; }

    public SensorReading(string deviceId, double value)
    {
        DeviceId = deviceId;
        Value = value;
        Timestamp = DateTime.UtcNow;
    }

    // Aggregate load of two meters
    public static SensorReading operator +(SensorReading a, SensorReading b)
        => new($"{a.DeviceId}+{b.DeviceId}", a.Value + b.Value);

    // difference between two readings; used for spike detection
    public static SensorReading operator -(SensorReading a, SensorReading b)
        => new($"{a.DeviceId}-{b.DeviceId}", a.Value - b.Value);
}

