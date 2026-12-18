using SmartX.Api.Models;
using SmartX.Api.Services;

namespace SmartX.Api.Endpoints;

// handles manual override commands for actuator devices
// stores commands in a stack so that the most recent action can be undone first
// also provides access to the command history
// Microsoft (n.d.) EndpointRouteBuilderExtensions.MapGroup.
// Available at: https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.builder.endpointroutebuilderextensions.mapgroup
// [Accessed: 15 October 2026]
public static class CommandEndpoints
{
    // defines the manual override actions supported by the system
    private static readonly HashSet<string> AllowedActions = new() { "TriggerPump", "ToggleRelay", "ShutDownValves" };

    // groups all command endpoints under the /commands route
    public static void MapCommandEndpoints(this WebApplication app)
    {
        var commands = app.MapGroup("/commands");

        // validates and applies a manual override command
        commands.MapPost("/", (OverrideCommandRequest request, LiveDeviceRegistry registry, CommandHistoryStack history) =>
        {
            // rejects actions that are not supported
            if (!AllowedActions.Contains(request.Action))
            {
                return Results.BadRequest($"Unknown action '{request.Action}'. Allowed: {string.Join(", ", AllowedActions)}.");
            }

            // checks whether the target device exists
            if (!registry.TryGet(request.DeviceId, out var device))
            {
                return Results.NotFound($"No live device '{request.DeviceId}'.");
            }

            // only actuator devices can receive override commands
            if (device.Category != SensorCategory.Actuator)
            {
                return Results.BadRequest("Override commands can only target Actuator devices.");
            }

            // updates the override state and retrieves its previous value
            registry.TrySetOverrideState(request.DeviceId, request.TargetState, out var previousState);

            // records the command so it can be undone later
            var command = new OverrideCommand(request.DeviceId, request.Action, previousState, request.TargetState, DateTime.UtcNow);
            history.Push(command);

            // returns the command that was applied
            return Results.Ok(command);
        });

        // undoes the most recent manual override command
        commands.MapPost("/undo", (CommandHistoryStack history, LiveDeviceRegistry registry) =>
        {
            // removes the latest command from the stack
            if (!history.TryPop(out var last))
            {
                return Results.NotFound("No commands to undo.");
            }

            // restores the device's previous override state
            registry.TrySetOverrideState(last.DeviceId, last.PreviousState, out _);

            // returns the command that was undone
            return Results.Ok(new { Reverted = last });
        });

        // returns the command history with the newest commands first
        commands.MapGet("/history", (CommandHistoryStack history) => Results.Ok(history.Snapshot()));
    }
}