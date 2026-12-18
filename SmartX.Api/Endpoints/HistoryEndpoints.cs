using Microsoft.AspNetCore.Mvc;
using SmartX.Api.Services;

namespace SmartX.Api.Endpoints;

// historical queries answered by the AVL index, plus the seeding and benchmark
// endpoints
// Microsoft (n.d.) EndpointRouteBuilderExtensions.MapGroup.
// Available at: https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.builder.endpointroutebuilderextensions.mapgroup
// [Accessed: 15 October 2026]
public static class HistoryEndpoints
{
    public static void MapHistoryEndpoints(this WebApplication app)
    {
        var history = app.MapGroup("/history");

        // every device that has history, with the shape of its tree
        history.MapGet("/", (TelemetryHistoryIndex index) => Results.Ok(index.GetOverview()));

        // readings between two times, (e.g. /history/ENV-1?from=2026-11-12T10:00:00Z&to=2026-11-12T11:00:00Z)
        history.MapGet("/{deviceId}", (string deviceId,
            [FromQuery(Name = "from")] DateTime rangeStart,
            [FromQuery(Name = "to")] DateTime rangeEnd,
            TelemetryHistoryIndex index,
            int limit = 200) =>
        {
            var start = ToUtc(rangeStart);
            var end = ToUtc(rangeEnd);

            if (start > end)
            {
                return Results.BadRequest("'from' must not be after 'to'.");
            }

            return Results.Ok(index.Query(deviceId, start, end, Math.Clamp(limit, 1, 5000)));
        });

        app.MapPost("/seed/telemetry", (TelemetrySeeder seeder, int devices = 5, int readingsPerDevice = 20000, int hours = 24) =>
            Results.Ok(seeder.Seed(devices, readingsPerDevice, hours)));

        app.MapGet("/benchmark/range", (string sizes = "1000,10000,100000", int queries = 200, int window = 100) =>
        {
            var parsed = sizes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => int.TryParse(s, out var n) ? Math.Clamp(n, 100, 500_000) : 0)
                .Where(n => n > 0)
                .Take(5)
                .ToList();

            if (parsed.Count == 0)
            {
                return Results.BadRequest("Give sizes as a comma separated list, e.g. 1000,20000,100000.");
            }

            return Results.Ok(RangeQueryBenchmark.Run(parsed, Math.Clamp(queries, 10, 2000), Math.Clamp(window, 1, 1000)));
        });
    }

    // Binding turns "...Z" into local time, which would shift the window by the machine's offset
    // Everything stored is UTC, so its converted back, and read an unmarked time as UTC
    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => value
    };
}
