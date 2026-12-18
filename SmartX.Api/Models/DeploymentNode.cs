namespace SmartX.Api.Models;

public class DeploymentNode
{
    public string Name { get; }
    public bool IsConfigured { get; set; }
    public List<DeploymentNode> Children { get; } = new();

    // One level of the physical deployment hierarchy
    // Nodes nest via children, mirroring the actual site layout.
    public DeploymentNode(string name, bool isConfigured = true)
    {
        Name = name;
        IsConfigured = isConfigured;
    }

    // Recursively confirms every remaining segment of a deployment path exists
    // in the tree and is configured, before the API accepts telemetry claiming
    // to come from that location. Calls on the root with the remaining path (root's own name already matched)

    // Source: GeeksforGeeks (2026) Recursion in C#. Available at:
    // https://www.geeksforgeeks.org/c-sharp/recursion-in-c-sharp/
    // [Accessed: 10 September 2026]
    public bool ValidatePath(Queue<string> remainingSegments)
    {
        if (!IsConfigured)
        {
            return false; // if this level is disabled, then the whole path fails
        }

        if (remainingSegments.Count == 0)
        {
            return true; // base case: reached the end of the path, and this node is fine
        }

        var nextSegment = remainingSegments.Dequeue();
        var child = Children.FirstOrDefault(c => c.Name == nextSegment);

        if (child is null)
        {
            return false; // path references a zone that doesn't exist
        }

        return child.ValidatePath(remainingSegments); // recursive case
    }

    // Recursively walks the tree from this node down, returning every valid
    // full path, e.g. Facility A/Zone 1/Sub-Zone B. A real choosable list of locations instead of free text 
    public List<string> CollectValidPaths(string prefix = "")
    {
        var currentPath = prefix.Length == 0 ? Name : $"{prefix}/{Name}";
        var paths = new List<string> { currentPath };

        foreach (var child in Children)
        {
            paths.AddRange(child.CollectValidPaths(currentPath));
        }

        return paths;
    }
}

