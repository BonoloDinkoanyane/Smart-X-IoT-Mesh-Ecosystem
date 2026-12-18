namespace SmartX.Api.Models;

//this is the command the user sends to override a device state (which actuator, which action to turn on/off)
public record OverrideCommandRequest(string DeviceId, string Action, bool TargetState);

// this is what gets pushed on the undo stack
// PreviousState is captured at issue time,
// which is what lets undo restore the device exactly as it was
public record OverrideCommand(string DeviceId, string Action, bool PreviousState, bool NewState, DateTime IssuedAt);