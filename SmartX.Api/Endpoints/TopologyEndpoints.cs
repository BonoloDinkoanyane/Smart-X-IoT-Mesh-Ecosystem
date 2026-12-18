using SmartX.Api.Services;

namespace SmartX.Api.Endpoints;

// full topology for drawing, a compact summary for checking, reachability
// by subnet, and failing or restoring a node to watch the routes heal
// Microsoft (n.d.) EndpointRouteBuilderExtensions.MapGroup.
// Available at: https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.builder.endpointroutebuilderextensions.mapgroup
// [Accessed: 15 October 2026]
public static class TopologyEndpoints
{
    public static void MapTopologyEndpoints(this WebApplication app)
    {
        var topology = app.MapGroup("/topology");

        topology.MapGet("/", (MeshTopologyService mesh) => Results.Ok(mesh.GetSnapshot()));

        topology.MapGet("/summary", (MeshTopologyService mesh) =>
        {
            var s = mesh.GetSnapshot();

            return Results.Ok(new
            {
                Nodes = s.Nodes.Count,
                Links = s.Links.Count,
                MstLinks = s.Links.Count(l => l.InMst),
                s.MstCost,
                s.KruskalCost,
                s.MstAlgorithmsAgree,
                s.BaselineCost,
                s.Reachable,
                s.Down,
                s.CutOff,
                s.DownIds,
                s.CutOffIds,
                Rerouted = s.Routes.Where(r => r.Rerouted).Select(r => new
                {
                    r.NodeId,
                    WasPath = r.PreviousPath,
                    WasCost = r.PreviousCost,
                    NowPath = r.Path,
                    NowCost = r.Cost
                })
            });
        });

        topology.MapGet("/reachable", (MeshTopologyService mesh, string? subnet) =>
            Results.Ok(mesh.GetReachability(subnet)));

        topology.MapPost("/nodes/{id}/fail", (string id, MeshTopologyService mesh) =>
            mesh.Fail(id)
                ? Results.Ok(new { Id = id, Failed = true })
                : Results.NotFound($"'{id}' is unknown, or is the gateway, which cannot fail."));

        topology.MapPost("/nodes/{id}/restore", (string id, MeshTopologyService mesh) =>
            mesh.Restore(id)
                ? Results.Ok(new { Id = id, Failed = false })
                : Results.NotFound($"'{id}' was not manually failed. A node that stopped reporting returns by itself once it reports again."));
    }
}
