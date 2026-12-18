namespace SmartX.Api.Models;

// records compare by value, so two instances with the same device and kind are the same element in a
// HashSet, which is what makes duplicate suppression work
public record ActiveErrorState(string DeviceId, string Kind);

// tracks one error at a time per device, so that we can suppress
// duplicates and only show the most recent one
public static class ErrorKinds
{
    public const string Disconnected = "disconnected";
    public const string CriticalReading = "critical-reading";
}