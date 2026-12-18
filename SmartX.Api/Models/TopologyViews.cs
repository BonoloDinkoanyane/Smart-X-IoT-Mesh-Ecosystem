namespace SmartX.Api.Models;

// status is:
// "up": reachable from the gateway
// "down": failed or offline
// "cut-off": up, but no route to the gateway
public record MeshNodeView(string Id, double X, double Y, string Subnet, bool IsGateway, string Status);

public record MeshLinkView(string A, string B, double Weight, bool InMst);

// A node's route to the gateway along the spanning tree
// rerouted means it differs from the route the node would use if every node were up,
// and PreviousPath and PreviousCost show that route
public record MeshRoute(
    string NodeId,
    IReadOnlyList<string> Path,
    int Hops,
    double Cost,
    bool Rerouted,
    IReadOnlyList<string>? PreviousPath,
    double? PreviousCost);

public record TopologySnapshot(
    IReadOnlyList<MeshNodeView> Nodes,
    IReadOnlyList<MeshLinkView> Links,
    IReadOnlyList<MeshRoute> Routes,
    double MstCost,
    double KruskalCost,
    bool MstAlgorithmsAgree,
    double BaselineCost,
    int Reachable,
    int Down,
    int CutOff,
    IReadOnlyList<string> DownIds,
    IReadOnlyList<string> CutOffIds);

public record ReachableNode(string Id, int Hops);

public record ReachabilityReport(
    string? Subnet,
    IReadOnlyList<ReachableNode> Connected,
    IReadOnlyList<string> Down,
    IReadOnlyList<string> CutOff);
