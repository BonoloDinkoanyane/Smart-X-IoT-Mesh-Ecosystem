using SmartX.Api.Models;
using System.Globalization;

namespace SmartX.Api.Factories;

// Builds the correctly-typed TelemetryPacket<T> for a given sensor category,
//so that ingestion endpoints don't need to know which type each category maps to
public static class TelemetryPacketFactory
{
    public static ITelemetryPacket Create(SensorCategory category, string deviceId, string rawValue)
    {
        return category switch
        {
            SensorCategory.Environmental => new TelemetryPacket<float>(deviceId, float.Parse(rawValue, CultureInfo.InvariantCulture), "%"),
            SensorCategory.PowerConsumption => new TelemetryPacket<int>(deviceId, int.Parse(rawValue, CultureInfo.InvariantCulture), "W"),
            SensorCategory.Actuator => new TelemetryPacket<bool>(deviceId, bool.Parse(rawValue), ""),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown sensor category")
        };
    }
}
