using SmartX.Api.Models;

namespace SmartX.Api.Services;

// this class decides whether a reading is critical enough to skip the standard queue
// actuators report on/off states, so no numeric limit applies to them
public static class AlertRules
{
    public static bool TryEvaluate(SensorCategory category, double value, out int severity, out string reason)
    {
        severity = 0;
        reason = string.Empty;

        switch (category)
        {
            case SensorCategory.Environmental when value >= 90:
                severity = value >= 95 ? 9 : 7;
                reason = "Environmental reading critically high";
                return true;

            case SensorCategory.Environmental when value <= 5:
                severity = 8;
                reason = "Environmental reading critically low";
                return true;

            case SensorCategory.PowerConsumption when value >= 1800:
                severity = value >= 1950 ? 10 : 8;
                reason = "Power spike";
                return true;

            default:
                return false;
        }
    }

    // Gets the warning threshold for a sensor category before readings become critical
    public static bool TryGetWarningLevel(SensorCategory category, out double level)
    {
        level = category switch
        {
            SensorCategory.Environmental => 75,
            SensorCategory.PowerConsumption => 1500,
            _ => 0
        };

        return level > 0;
    }
}
