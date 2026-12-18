using SmartX.Api.Collections;
using SmartX.Api.Models;

namespace SmartX.Api.Services;

// owns the mesh; registered devices become nodes, links form between nodes in radio range, and
// the live state decides which nodes are up
// The gateway is the root every route leads to
// link cost follows the first-order radio model:
// fixed electronics energy at each end of a hop plus an amplifier cost that grows with the
// square of the distance, using the constants published for it
public class MeshTopologyService
{
    public const string GatewayId = "GATEWAY";

    private const double RadioRange = 24;        // metres a node can reach directly
    private const double SpiralSpacing = 10;     // metres, spreads nodes out from the gateway
    private const double GoldenAngle = 2.399963229728653;
    private const double HopElectronics = 100;   // nJ per bit: 50 transmit electronics + 50 receive electronics
    private const double AmplifierCost = 0.1;    // nJ per bit per metre squared (100 pJ/bit/m2)

    private readonly MeshGraph _graph = new();
    private readonly HashSet<string> _failed = new();
    private readonly LiveDeviceRegistry _registry;
    private readonly object _lock = new();
    private int _placed;

    public MeshTopologyService(LiveDeviceRegistry registry)
    {
        _registry = registry;
        _graph.AddNode(new MeshNode(GatewayId, 0, 0, "Gateway", IsGateway: true));
    }

    // adds a device as a node and links it to every node within radio range
    public void AddDevice(SensorProfile profile)
    {
        lock (_lock)
        {
            if (_graph.TryGetNode(profile.DeviceId, out _)) return;

            // golden-angle spiral
            var radius = SpiralSpacing * Math.Sqrt(_placed + 1);
            var angle = _placed * GoldenAngle;
            _placed++;

            var node = new MeshNode(
                profile.DeviceId,
                Math.Round(radius * Math.Cos(angle), 1),
                Math.Round(radius * Math.Sin(angle), 1),
                SubnetOf(profile.Location),
                IsGateway: false);

            var existing = _graph.Nodes.ToList(); // taken before the new node is added
            _graph.AddNode(node);

            var linked = false;
            foreach (var other in existing)
            {
                var distance = Distance(node, other);
                if (distance > RadioRange) continue;

                _graph.AddLink(node.Id, other.Id, LinkCost(distance));
                linked = true;
            }

            // links to the nearest node so the mesh stays connected
            if (!linked)
            {
                var nearest = existing.MinBy(o => Distance(node, o))!;
                _graph.AddLink(node.Id, nearest.Id, LinkCost(Distance(node, nearest)));
            }
        }
    }

    // marks a node as failed. The gateway cannot fail
    // fals if the node is unknown or already failed
    public bool Fail(string id)
    {
        lock (_lock)
        {
            if (id == GatewayId || !_graph.TryGetNode(id, out _)) return false;

            _failed.Add(id);
            return true;
        }
    }

    // clearss a manual failure
    // False if the node was not manually failed
    public bool Restore(string id)
    {
        lock (_lock) { return _failed.Remove(id); }
    }

    // node status, links with the spanning tree marked,
    // each node's route to the gateway, and which routes changed because of failures
    public TopologySnapshot GetSnapshot()
    {
        lock (_lock)
        {
            var isUp = BuildIsUp();

            var bfs = _graph.Bfs(GatewayId, isUp);
            var prim = _graph.Prim(GatewayId, isUp);
            var kruskal = _graph.Kruskal(bfs.Hops.ContainsKey); // same node set as Prim, so the totals must match
            var baseline = _graph.Prim(GatewayId, _ => true);   // the routes when every node is up

            var inMst = prim.Links.ToHashSet();

            var nodes = _graph.Nodes
                .Select(n => new MeshNodeView(n.Id, n.X, n.Y, n.Subnet, n.IsGateway,
                    !isUp(n.Id) ? "down" : bfs.Hops.ContainsKey(n.Id) ? "up" : "cut-off"))
                .ToList();

            var links = _graph.Links
                .Select(l => new MeshLinkView(l.A, l.B, l.Weight, inMst.Contains(l)))
                .ToList();

            var routes = new List<MeshRoute>();
            foreach (var node in _graph.Nodes
                         .Where(n => !n.IsGateway && bfs.Hops.ContainsKey(n.Id))
                         .OrderBy(n => n.Id, StringComparer.Ordinal))
            {
                var path = MeshGraph.PathToRoot(prim, node.Id, GatewayId);
                var usual = MeshGraph.PathToRoot(baseline, node.Id, GatewayId);
                var rerouted = !path.SequenceEqual(usual);

                routes.Add(new MeshRoute(
                    node.Id, path, path.Count - 1, PathCost(prim, node.Id),
                    rerouted, rerouted ? usual : null, rerouted ? PathCost(baseline, node.Id) : null));
            }

            var downIds = nodes.Where(n => n.Status == "down").Select(n => n.Id).ToList();
            var cutOffIds = nodes.Where(n => n.Status == "cut-off").Select(n => n.Id).ToList();

            return new TopologySnapshot(
                nodes, links, routes,
                Math.Round(prim.TotalWeight, 1),
                Math.Round(kruskal.TotalWeight, 1),
                Math.Abs(prim.TotalWeight - kruskal.TotalWeight) < 1e-6 && prim.Links.Count == kruskal.Links.Count,
                Math.Round(baseline.TotalWeight, 1),
                bfs.Hops.Count - 1, // the gateway is not a device
                downIds.Count, cutOffIds.Count, downIds, cutOffIds);
        }
    }

    // which devices are connected to the gateway (nearest first, with hop counts), which are
    // down, and which are up but cut off
    // optional subnet narrows it to one sub-zone
    public ReachabilityReport GetReachability(string? subnet)
    {
        lock (_lock)
        {
            var isUp = BuildIsUp();
            var bfs = _graph.Bfs(GatewayId, isUp);

            bool InScope(MeshNode n) =>
                !n.IsGateway
                && (string.IsNullOrWhiteSpace(subnet) || string.Equals(n.Subnet, subnet, StringComparison.OrdinalIgnoreCase));

            var connected = new List<ReachableNode>();
            foreach (var id in bfs.Order)
            {
                if (_graph.TryGetNode(id, out var node) && InScope(node))
                {
                    connected.Add(new ReachableNode(id, bfs.Hops[id]));
                }
            }

            var scoped = _graph.Nodes.Where(InScope).ToList();

            var down = scoped.Where(n => !isUp(n.Id))
                .Select(n => n.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();

            var cutOff = scoped.Where(n => isUp(n.Id) && !bfs.Hops.ContainsKey(n.Id))
                .Select(n => n.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();

            return new ReachabilityReport(string.IsNullOrWhiteSpace(subnet) ? null : subnet, connected, down, cutOff);
        }
    }

    // reads the live state once, so a whole computation sees one consistent picture
    // calls it while holding the lock
    // a device that has never reported counts as up, it is installed
    // but silent, whereas one that reported and then went offline is down
    private Func<string, bool> BuildIsUp()
    {
        var states = _registry.Snapshot().ToDictionary(d => d.DeviceId);

        return id => id == GatewayId
            || (!_failed.Contains(id)
                && !(states.TryGetValue(id, out var state) && state.LastSeen is not null && !state.IsOnline));
    }

    private static double PathCost(SpanningTree tree, string node)
    {
        double cost = 0;
        var current = node;

        while (tree.Parents.TryGetValue(current, out var step))
        {
            cost += step.Weight;
            current = step.Parent;
        }

        return Math.Round(cost, 1);
    }

    private static double Distance(MeshNode a, MeshNode b) =>
        Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private static double LinkCost(double distance) =>
        Math.Round(HopElectronics + AmplifierCost * distance * distance, 1);

    private static string SubnetOf(string location) =>
        location.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "Unassigned";
}
