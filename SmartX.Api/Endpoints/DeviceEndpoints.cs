using SmartX.Api.Services;

namespace SmartX.Api.Endpoints;

// provides read-only endpoints for viewing device states, active errors,
// telemetry history, and processed alerts
// used by the dashboard to display current and historical information
// Source: Microsoft (n.d.) EndpointRouteBuilderExtensions.MapGroup. Available at:
// https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.builder.endpointroutebuilderextensions.mapgroup
// [Accessed: 15 October 2026]
public static class DeviceEndpoints
{
    // registers the endpoints used to retrieve device information
    public static void MapDeviceEndpoints(this WebApplication app)
    {
        // groups device-related endpoints under the /devices route
        var devices = app.MapGroup("/devices");

        // returns the current state of all registered devices
        devices.MapGet("/", (LiveDeviceRegistry registry) => Results.Ok(registry.Snapshot()));

        // returns active errors and the number of suppressed duplicates
        devices.MapGet("/errors", (ActiveErrorTracker errors) =>
            Results.Ok(new { Active = errors.Snapshot(), errors.DuplicatesSuppressed }));

        // finds a device by its ID or returns 404 if it does not exist
        devices.MapGet("/{deviceId}", (string deviceId, LiveDeviceRegistry registry) =>
            registry.TryGet(deviceId, out var device)
                ? Results.Ok(device)
                : Results.NotFound($"No live device '{deviceId}'."));

        // returns a device's recent telemetry readings, defaulting to 50
        devices.MapGet("/{deviceId}/history", (string deviceId, SortedTelemetryLog log, int count = 50) =>
            Results.Ok(log.GetRecent(deviceId, count)));

        // returns the processed alert history, with the newest alerts first
        app.MapGet("/alerts", (AlertLog alertLog) => Results.Ok(alertLog.Snapshot()));
    }
}