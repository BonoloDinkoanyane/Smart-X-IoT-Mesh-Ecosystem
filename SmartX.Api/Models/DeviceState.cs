namespace SmartX.Api.Models;

// live state for one device
// its immutable, so every update is a copy made with
// "with", and a snapshot handed to a caller can never change underneath it
public record DeviceState(
    string DeviceId,
    SensorCategory Category,
    bool IsOnline,
    DateTime? LastSeen,
    double? LastValue,
    string? LastDisplayValue,
    bool OverrideState,
    bool HasActiveAlert);