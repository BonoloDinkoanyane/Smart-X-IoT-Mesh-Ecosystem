using System.Diagnostics.CodeAnalysis;

namespace SmartX.Api.Collections;

public record MeshNode(string Id, double X, double Y, string Subnet, bool IsGateway);

// An undirected link. Weight is the energy cost of sending across it
public record MeshLink(string A, string B, double Weight);

public record BfsResult(IReadOnlyList<string> Order, IReadOnlyDictionary<string, int> Hops);

public record SpanningTree(
    IReadOnlyList<MeshLink> Links,
    double TotalWeight,
    IReadOnlyDictionary<string, (string Parent, double Weight)> Parents);

// a weighted, undirected graph stored as adjacency lists: each node keeps the list of links
// touching it, so visiting a node's neighbours costs only its own degree
// it holds the structure and the three algorithms that run on it
// callers say which nodes are currently up, so a failed node is skipped without changing the graph itself
// not thread-safe, so the owning service locks around it
public class MeshGraph
{
    private readonly Dictionary<string, MeshNode> _nodes = new();
    private readonly Dictionary<string, List<MeshLink>> _adjacency = new();
    private readonly List<MeshLink> _links = new();

    public IReadOnlyCollection<MeshNode> Nodes => _nodes.Values;
    public IReadOnlyList<MeshLink> Links => _links;

    public bool TryGetNode(string id, [MaybeNullWhen(false)] out MeshNode node) => _nodes.TryGetValue(id, out node);

    public void AddNode(MeshNode node)
    {
        if (_nodes.TryAdd(node.Id, node))
        {
            _adjacency[node.Id] = new List<MeshLink>();
        }
    }

    public void AddLink(string a, string b, double weight)
    {
        if (a == b || !_nodes.ContainsKey(a) || !_nodes.ContainsKey(b)) return;

        var link = new MeshLink(a, b, weight);
        _links.Add(link);
        _adjacency[a].Add(link); // stored under both ends, the graph is undirected
        _adjacency[b].Add(link);
    }

    private static string Other(MeshLink link, string from) => link.A == from ? link.B : link.A;

    // breadth-first search from start, through up nodes only
    // it visits nodes nearest first, so it hops the fewest links from start
    // everything reached is connected, anything up but absent from the result is cut off. Runs in O(V + E).
    // Sedgewick, R. and Wayne, K. (2011) '4.1 Undirected graphs', Algorithms, 4th edn.
    // Available at: https://algs4.cs.princeton.edu/41graph/ (2011)
    // [Accessed: 12 November 2026]
    public BfsResult Bfs(string start, Func<string, bool> isUp)
    {
        var order = new List<string>();
        var hops = new Dictionary<string, int>(); // doubles as the visited set

        if (!_nodes.ContainsKey(start) || !isUp(start)) return new BfsResult(order, hops);

        var frontier = new Queue<string>();
        frontier.Enqueue(start);
        hops[start] = 0;

        while (frontier.Count > 0)
        {
            var current = frontier.Dequeue();
            order.Add(current);

            foreach (var link in _adjacency[current])
            {
                var next = Other(link, current);
                if (hops.ContainsKey(next) || !isUp(next)) continue;

                hops[next] = hops[current] + 1;
                frontier.Enqueue(next);
            }
        }

        return new BfsResult(order, hops);
    }

    // Prim's algorithm: grow one tree outward from root, always taking the cheapest link that
    // reaches a node not yet in the tree
    // the result is the cheapest set of links that connects every reachable node to root,
    // so each node's route to root runs along it
    // a priority queue hands back the cheapest candidate link
    // Sedgewick, R. and Wayne, K. (2011) '4.3 Minimum spanning trees', Algorithms, 4th edn.
    // Available at: https://algs4.cs.princeton.edu/43mst/ (2011)
    // [Accessed: 12 November 2026]
    public SpanningTree Prim(string root, Func<string, bool> isUp)
    {
        var chosen = new List<MeshLink>();
        var parents = new Dictionary<string, (string Parent, double Weight)>();
        var inTree = new HashSet<string>();
        double total = 0;

        if (!_nodes.ContainsKey(root) || !isUp(root)) return new SpanningTree(chosen, 0, parents);

        // candidate links leaving the tree, cheapest first, each remembering its end already in the tree
        var candidates = new PriorityQueue<(MeshLink Link, string From), double>();

        void Visit(string node)
        {
            inTree.Add(node);

            foreach (var link in _adjacency[node])
            {
                var other = Other(link, node);
                if (!inTree.Contains(other) && isUp(other))
                {
                    candidates.Enqueue((link, node), link.Weight);
                }
            }
        }

        Visit(root);

        while (candidates.TryDequeue(out var candidate, out _))
        {
            var next = Other(candidate.Link, candidate.From);
            if (inTree.Contains(next)) continue; // stale entry; this node already joined by a cheaper link

            chosen.Add(candidate.Link);
            parents[next] = (candidate.From, candidate.Link.Weight);
            total += candidate.Link.Weight;
            Visit(next);
        }

        return new SpanningTree(chosen, total, parents);
    }

    // Kruskal's algorithm: takes the vheapest links first, skipping any that would close a loop
    // Source: Sedgewick, R. and Wayne, K. (2011) '4.3 Minimum spanning trees', Algorithms, 4th edn.
    // Available at: https://algs4.cs.princeton.edu/43mst/ (2011)
    // [Accessed: 12 November 2026]
    public SpanningTree Kruskal(Func<string, bool> include)
    {
        var sets = new DisjointSet(_nodes.Keys.Where(include));
        var chosen = new List<MeshLink>();
        double total = 0;

        foreach (var link in _links.Where(l => include(l.A) && include(l.B)).OrderBy(l => l.Weight))
        {
            if (!sets.Union(link.A, link.B)) continue; // would close a loop

            chosen.Add(link);
            total += link.Weight;
        }

        return new SpanningTree(chosen, total, new Dictionary<string, (string Parent, double Weight)>());
    }

    // the route from a node to the root, following parent links up the tree
    public static IReadOnlyList<string> PathToRoot(SpanningTree tree, string node, string root)
    {
        var path = new List<string> { node };
        var current = node;

        while (current != root && tree.Parents.TryGetValue(current, out var step))
        {
            current = step.Parent;
            path.Add(current);
        }

        return path;
    }

    private sealed class DisjointSet
    {
        private readonly Dictionary<string, string> _parent = new();
        private readonly Dictionary<string, int> _rank = new();

        public DisjointSet(IEnumerable<string> items)
        {
            foreach (var item in items)
            {
                _parent[item] = item;
                _rank[item] = 0;
            }
        }

        private string Find(string item)
        {
            // path halving: point each visited node at its grandparent, flattening the tree as we go
            while (_parent[item] != item)
            {
                _parent[item] = _parent[_parent[item]];
                item = _parent[item];
            }

            return item;
        }

        // joins two sets by rank
        // false if they were already one set
        public bool Union(string a, string b)
        {
            var rootA = Find(a);
            var rootB = Find(b);
            if (rootA == rootB) return false;

            if (_rank[rootA] < _rank[rootB]) (rootA, rootB) = (rootB, rootA);

            _parent[rootB] = rootA;
            if (_rank[rootA] == _rank[rootB]) _rank[rootA]++;
            return true;
        }
    }
}
