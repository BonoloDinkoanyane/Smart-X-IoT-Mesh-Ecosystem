using SmartX.Api.Models;
using SmartX.Api.Repositories;
using SmartX.Api.Services;
using SmartX.Api.Factories;

namespace SmartX.Api.Endpoints;

// Maps all sensor-related HTTP endpoints onto the app

// Route group pattern: Microsoft (n.d.) EndpointRouteBuilderExtensions.MapGroup.
// Available at: https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.builder.endpointroutebuilderextensions.mapgroup
// [Accessed: 13 September 2026]
public static class SensorEndpoints
{
    public static void MapSensorEndpoints(this WebApplication app)
    {
        var sensors = app.MapGroup("/sensors");
        var telemetry = app.MapGroup("/telemetry");

        // registers a new sensor after validating its ID and facility location
        sensors.MapPost("/", (SensorProfile profile, ISensorRepository repo,
            LiveDeviceRegistry registry, MeshTopologyService mesh, DeploymentNode facilityRoot) =>
        {
            // prevents registering multiple sensors with the same device ID
            if (repo.GetById(profile.DeviceId) is not null)
            {
                return Results.Conflict($"Sensor '{profile.DeviceId}' is already registered.");
            }

            // splits the location path into a queue of facility sections
            var segments = new Queue<string>(profile.Location.Split('/'));

            // checks whether the location starts with the correct facility
            if (segments.Count == 0 || segments.Dequeue() != facilityRoot.Name)
            {
                return Results.BadRequest($"'{profile.Location}' does not start at a known facility.");
            }

            // checks whether the remaining location path exists and is enabled
            if (!facilityRoot.ValidatePath(segments))
            {
                return Results.BadRequest($"'{profile.Location}' is invalid or disabled.");
            }

            // saves the sensor profile and registers its initial live state
            repo.Add(profile);
            registry.Register(profile);
            mesh.AddDevice(profile); // the new device joins the mesh graph

            // returns the registered sensor with its resource URL
            return Results.Created($"/sensors/{profile.DeviceId}", profile);
        });

        // GET /sensors: method lists all registered sensors
        sensors.MapGet("/", (ISensorRepository repo) => Results.Ok(repo.GetAll()));

        // validates incoming telemetry and adds it to the appropriate processing queue
        telemetry.MapPost("/", (TelemetryIngestRequest request, LiveDeviceRegistry registry,
            TelemetryIngestionQueue standardQueue, CriticalAlertQueue criticalQueue) =>
        {
            // checks whether the device exists using a dictionary lookup
            if (!registry.TryGet(request.DeviceId, out var device))
            {
                return Results.NotFound($"No registered sensor with ID '{request.DeviceId}'.");
            }

            // validates the reading before adding it to a queue
            ITelemetryPacket packet;
            try
            {
                packet = TelemetryPacketFactory.Create(device.Category, request.DeviceId, request.RawValue);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                return Results.BadRequest($"'{request.RawValue}' is not a valid {device.Category} reading.");
            }

            // records when the reading arrived and converts it to a numeric value
            var receivedAt = DateTime.UtcNow;
            TelemetryValueParser.TryParseNumeric(request.RawValue, out var numeric);

            // checks whether the reading exceeds the critical threshold
            if (AlertRules.TryEvaluate(device.Category, numeric, out var severity, out var reason))
            {
                // adds critical readings to the priority queue for urgent processing
                criticalQueue.Enqueue(new TelemetryAlert(
                    request.DeviceId, device.Category, ErrorKinds.CriticalReading,
                    reason, severity, request.RawValue, numeric, receivedAt));

                // confirms the reading was accepted into the priority queue
                return Results.Accepted(value: new { packet.DeviceId, packet.DisplayValue, packet.Unit, Queue = "priority", Severity = severity });
            }

            // adds normal readings to the standard FIFO queue
            standardQueue.Enqueue(new QueuedTelemetry(request.DeviceId, device.Category, request.RawValue, receivedAt));

            // confirms the reading was accepted into the standard queue
            return Results.Accepted(value: new { packet.DeviceId, packet.DisplayValue, packet.Unit, Queue = "standard" });
        });

        // returns the number of readings waiting in each queue
        telemetry.MapGet("/queue", (TelemetryIngestionQueue standardQueue, CriticalAlertQueue criticalQueue, LiveDeviceRegistry registry) =>
            Results.Ok(new
                {
                    Standard = standardQueue.Count,
                    Critical = criticalQueue.Count,
                    StaleRejected = registry.StaleReadingsRejected
        }));

        // POST /sensors/{deviceId}/attachments: attaches a config file, photo, or log
        sensors.MapPost("/{deviceId}/attachments", async (string deviceId, IFormFile file, ISensorRepository repo) =>
        {
            var sensor = repo.GetById(deviceId);
            if (sensor is null)
            {
                return Results.NotFound($"No registered sensor with ID '{deviceId}'.");
            }

            var uploadsFolder = Path.Combine(AppContext.BaseDirectory, "attachments", deviceId);
            Directory.CreateDirectory(uploadsFolder);

            var savePath = Path.Combine(uploadsFolder, file.FileName);
            await using var stream = File.Create(savePath);
            await file.CopyToAsync(stream);

            sensor.AttachmentPaths.Add(savePath);
            return Results.Ok(new { sensor.DeviceId, Attached = file.FileName });
        }).Accepts<IFormFile>("multipart/form-data")
        .DisableAntiforgery();
        // File upload binding: Microsoft (n.d.) Parameter binding in Minimal API apps.
        // Available at: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/parameter-binding?view=aspnetcore-8.0
        // [Accessed: 10 September 2026]

        // testing hooks that hold readings in the queues so depth and ordering can be observed
        telemetry.MapPost("/queue/pause", (ProcessingGate gate) =>
        {
            gate.Pause();
            return Results.Ok(new { Paused = true });
        });

        telemetry.MapPost("/queue/resume", (ProcessingGate gate) =>
        {
            gate.Resume();
            return Results.Ok(new { Paused = false });
        });
    }
}
