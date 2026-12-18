namespace SmartX.Api.Collections;

// matching values in key order, and how many nodes the search had to examine
// NodesVisited is what shows a range query is not scanning the whole tree
public record RangeQueryResult<TValue>(IReadOnlyList<TValue> Items, int NodesVisited);

// after every insert, the avl walks back up the
// insertion path and rotates wherever one side has become two levels taller than the
// other, so the height stays near log2(n) however the keys arrive
// equal keys are allowed and go to the right
public class AvlTree<TKey, TValue> where TKey : IComparable<TKey>
{
    private sealed class Node
    {
        public Node(TKey key, TValue value)
        {
            Key = key;
            Value = value;
        }

        public TKey Key { get; }
        public TValue Value { get; }
        public Node? Left { get; set; }
        public Node? Right { get; set; }
        public int Height { get; set; } = 1; // a lone node has height 1
    }

    private readonly bool _balanced;
    private Node? _root;
    private int _plainHeight;

    public AvlTree(bool balanced = true)
    {
        _balanced = balanced;
    }

    public int Count { get; private set; }

    /// <summary>Rotations performed so far, the cost of keeping the tree balanced.</summary>
    public long Rotations { get; private set; }

    public int Height => _balanced ? HeightOf(_root) : _plainHeight;

    // The most levels an AVL tree holding this many nodes can ever have
    public static int MaxHeightFor(int nodeCount) =>
        (int)Math.Floor(1.44 * Math.Log2(nodeCount + 2) - 0.328);

    public void Insert(TKey key, TValue value)
    {
        var added = new Node(key, value);

        if (_balanced)
        {
            _root = InsertBalanced(_root, added);
        }
        else
        {
            InsertUnbalanced(added);
        }

        Count++;
    }

    private Node InsertBalanced(Node? current, Node added)
    {
        if (current is null) return added;

        if (added.Key.CompareTo(current.Key) < 0)
        {
            current.Left = InsertBalanced(current.Left, added);
        }
        else
        {
            current.Right = InsertBalanced(current.Right, added); // equal keys go right
        }

        return Rebalance(current);
    }

    // a plain tree fed sorted keys is as deep as it has nodes,
    // and recursing that far would overflow the stack
    private void InsertUnbalanced(Node added)
    {
        if (_root is null)
        {
            _root = added;
            _plainHeight = 1;
            return;
        }

        var current = _root;
        var depth = 1;

        while (true)
        {
            depth++;

            if (added.Key.CompareTo(current.Key) < 0)
            {
                if (current.Left is null) { current.Left = added; break; }
                current = current.Left;
            }
            else
            {
                if (current.Right is null) { current.Right = added; break; }
                current = current.Right;
            }
        }

        _plainHeight = Math.Max(_plainHeight, depth);
    }

    private static int HeightOf(Node? node) => node?.Height ?? 0;

    private static void UpdateHeight(Node node) =>
        node.Height = 1 + Math.Max(HeightOf(node.Left), HeightOf(node.Right));

    private Node Rebalance(Node node)
    {
        UpdateHeight(node);
        var balance = HeightOf(node.Left) - HeightOf(node.Right);

        if (balance > 1)
        {
            // left-right case: the left child leans right, so straighten it first
            if (HeightOf(node.Left!.Left) < HeightOf(node.Left.Right))
            {
                node.Left = RotateLeft(node.Left);
            }

            return RotateRight(node);
        }

        if (balance < -1)
        {
            // right-left case: mirror image
            if (HeightOf(node.Right!.Right) < HeightOf(node.Right.Left))
            {
                node.Right = RotateRight(node.Right);
            }

            return RotateLeft(node);
        }

        return node;
    }

    private Node RotateRight(Node top)
    {
        var pivot = top.Left!;
        top.Left = pivot.Right;
        pivot.Right = top;

        UpdateHeight(top);
        UpdateHeight(pivot);
        Rotations++;
        return pivot;
    }

    private Node RotateLeft(Node top)
    {
        var pivot = top.Right!;
        top.Right = pivot.Left;
        pivot.Left = top;

        UpdateHeight(top);
        UpdateHeight(pivot);
        Rotations++;
        return pivot;
    }

    // every value whose key lies between low and high inclusive, in key order
    // subtrees that cannot hold a match are skipped
    // Written with an explicit stack instead of recursion, so even a degenerate plain tree
    // cannot overflow the call stack
    // Microsoft (n.d.) Stack<T> Class.
    // Available at: https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.stack-1
    // [Accessed: 12 November 2026]
    public RangeQueryResult<TValue> RangeQuery(TKey low, TKey high)
    {
        var items = new List<TValue>();
        var visited = 0;
        var pending = new Stack<Node>();
        var current = _root;

        while (current is not null || pending.Count > 0)
        {
            // go left, but only while the left subtree can stilll hold keys at or above low
            while (current is not null)
            {
                visited++;
                pending.Push(current);
                current = low.CompareTo(current.Key) <= 0 ? current.Left : null;
            }

            var node = pending.Pop();

            // in-order means every later node is at least as lrge, so stops once its past the range
            if (node.Key.CompareTo(high) > 0) break;

            if (node.Key.CompareTo(low) >= 0)
            {
                items.Add(node.Value);
            }

            current = node.Right;
        }

        return new RangeQueryResult<TValue>(items, visited);
    }

    // walks the whole tree and confirms key order, stored heights and the balance rule all hold
    // itz used by the benchmark to prove the tree stayed valid
    // balanced trees only.
    public bool VerifyInvariants() => _balanced && Verify(_root, null, null, out _);

    private static bool Verify(Node? node, Node? lower, Node? upper, out int height)
    {
        height = 0;
        if (node is null) return true;

        if (lower is not null && node.Key.CompareTo(lower.Key) < 0) return false;
        if (upper is not null && node.Key.CompareTo(upper.Key) > 0) return false;

        if (!Verify(node.Left, lower, node, out var leftHeight)) return false;
        if (!Verify(node.Right, node, upper, out var rightHeight)) return false;

        height = 1 + Math.Max(leftHeight, rightHeight);
        return node.Height == height && Math.Abs(leftHeight - rightHeight) <= 1;
    }
}