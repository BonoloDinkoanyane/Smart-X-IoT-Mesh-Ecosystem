using System.Globalization;

namespace SmartX.Api.Services;

// this method converts a raw reading into a number for logging and threshold checks
// booleans become 1 or 0
// InvariantCulture is deliberate so that a number parses the same on any machine,
// including ones whose locale uses a decimal comma
public static class TelemetryValueParser
{
    public static bool TryParseNumeric(string rawValue, out double value)
    {
        if (bool.TryParse(rawValue, out var flag))
        {
            value = flag ? 1 : 0;
            return true;
        }

        return double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}