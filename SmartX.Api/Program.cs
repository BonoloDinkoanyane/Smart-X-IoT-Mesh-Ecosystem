using SmartX.Api.Endpoints;
using SmartX.Api.Repositories;
using SmartX.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddSingleton<ISensorRepository, InMemorySensorRepository>();
builder.Services.AddSingleton(DeploymentTreeSeed.BuildDefaultTree());
builder.Services.AddSingleton(new TelemetryBatchStore(batchCount: 100, batchSize: 20));
builder.Services.AddSingleton<SensorWindowRegistry>();
builder.Services.AddSingleton<TelemetryIngestionQueue>();
builder.Services.AddSingleton<CriticalAlertQueue>();
builder.Services.AddSingleton<CommandHistoryStack>();
builder.Services.AddSingleton<LiveDeviceRegistry>();
builder.Services.AddSingleton<SortedTelemetryLog>();
builder.Services.AddSingleton<ActiveErrorTracker>();
builder.Services.AddSingleton<AlertLog>();
builder.Services.AddHostedService<TelemetryProcessor>();
builder.Services.AddSingleton<PredictiveActionEngine>();
builder.Services.AddSingleton<InsightService>();
builder.Services.AddSingleton<ProcessingGate>();
builder.Services.AddSingleton<TelemetryHistoryIndex>();
builder.Services.AddSingleton<TelemetrySeeder>();
builder.Services.AddSingleton<MeshTopologyService>();


builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowClient", policy =>
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "SmartX.Api v1");
    });
}

//app.UseHttpsRedirection();
app.UseCors("AllowClient");

app.MapSensorEndpoints();
app.MapCommandEndpoints();
app.MapDeviceEndpoints();
app.MapInsightEndpoints();
app.MapHistoryEndpoints();
app.MapTopologyEndpoints();

app.Run();
