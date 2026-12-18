namespace SmartX.Api.Models;

//a non-generic contract so the factory can hand back a packet without the caller needing to know T
public interface ITelemetryPacket
{
    string DeviceId { get; }
    string Unit { get; }
    DateTime Timestamp { get; }
    string DisplayValue { get; } // formatted value, for the UI without exposing T
}
