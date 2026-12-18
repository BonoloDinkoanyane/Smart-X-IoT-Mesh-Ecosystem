using System.Diagnostics;
using SmartX.Api.Collections;

namespace SmartX.Api.Services;

public record BenchmarkRow(
    int Readings,
    int AvlHeight,
    int MaxAvlHeight,
    int? PlainBstHeight,
    double LinearScanMicros,
    double AvlRangeMicros,
    double? PlainBstRangeMicros,
    double Speedup,
    bool ResultsMatch,
    bool AvlInvariantsHold,
    double SortedListLateInsertMicros,
    double AvlLateInsertMicros);

// measures the same range queries three ways: scanning a list, a plain binary search tree,
// and the AVL tree
// it then inserts out-of-order readings into a sorted list and into the
// tree
// queries are identical across structures and come from a fixed seed, so runs are
// comparable
public static class RangeQueryBenchmark
{
    // a plain tree fed sorted keys costs O(n squared) to build, so it is only built for small sizes
    private const int PlainBstLimit = 5_000;
    private const int LateInserts = 1_000;

    public static IReadOnlyList<BenchmarkRow> Run(IEnumerable<int> sizes, int queries, int window)
    {
        var rows = new List<BenchmarkRow>();

        foreach (var size in sizes)
        {
            rows.Add(RunOne(size, queries, Math.Min(window, size)));
        }

        return rows;
    }

    private static BenchmarkRow RunOne(int size, int queries, int window)
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        // one reading a second, arriving in order, the way a live device reports
        var entries = new List<TelemetryLogEntry>(size);
        for (var i = 0; i < size; i++)
        {
            entries.Add(new TelemetryLogEntry(start.AddSeconds(i), i % 100, string.Empty));
        }

        var avl = new AvlTree<DateTime, TelemetryLogEntry>();
        foreach (var entry in entries) avl.Insert(entry.Timestamp, entry);

        AvlTree<DateTime, TelemetryLogEntry>? plain = null;
        if (size <= PlainBstLimit)
        {
            plain = new AvlTree<DateTime, TelemetryLogEntry>(balanced: false);
            foreach (var entry in entries) plain.Insert(entry.Timestamp, entry);
        }

        var random = new Random(42);
        var lows = new DateTime[queries];
        var highs = new DateTime[queries];
        for (var q = 0; q < queries; q++)
        {
            var first = random.Next(0, size - window + 1);
            lows[q] = entries[first].Timestamp;
            highs[q] = entries[first + window - 1].Timestamp;
        }

        var linear = Time(queries, q => entries.Where(e => e.Timestamp >= lows[q] && e.Timestamp <= highs[q]).ToList().Count);
        var tree = Time(queries, q => avl.RangeQuery(lows[q], highs[q]).Items.Count);

        (double Micros, long Matched)? plainTimed = null;
        if (plain is { } plainTree)
        {
            plainTimed = Time(queries, q => plainTree.RangeQuery(lows[q], highs[q]).Items.Count);
        }

        // late readings arrive out of order
        var lateRandom = new Random(7);
        var late = new List<TelemetryLogEntry>(LateInserts);
        for (var i = 0; i < LateInserts; i++)
        {
            late.Add(new TelemetryLogEntry(start.AddSeconds(lateRandom.Next(0, size)).AddMilliseconds(500), 0, string.Empty));
        }

        var sortedList = new List<TelemetryLogEntry>(entries);
        var byTime = Comparer<TelemetryLogEntry>.Create((a, b) => a.Timestamp.CompareTo(b.Timestamp));

        var listStart = Stopwatch.GetTimestamp();
        foreach (var entry in late)
        {
            var at = sortedList.BinarySearch(entry, byTime);
            sortedList.Insert(at < 0 ? ~at : at, entry);
        }
        var listMicros = Stopwatch.GetElapsedTime(listStart).TotalMicroseconds / LateInserts;

        var treeStart = Stopwatch.GetTimestamp();
        foreach (var entry in late) avl.Insert(entry.Timestamp, entry);
        var treeMicros = Stopwatch.GetElapsedTime(treeStart).TotalMicroseconds / LateInserts;

        return new BenchmarkRow(
            Readings: size,
            AvlHeight: avl.Height,
            MaxAvlHeight: AvlTree<DateTime, TelemetryLogEntry>.MaxHeightFor(avl.Count),
            PlainBstHeight: plain?.Height,
            LinearScanMicros: Math.Round(linear.Micros, 1),
            AvlRangeMicros: Math.Round(tree.Micros, 1),
            PlainBstRangeMicros: plainTimed is { } p ? Math.Round(p.Micros, 1) : null,
            Speedup: tree.Micros > 0 ? Math.Round(linear.Micros / tree.Micros, 1) : 0,
            ResultsMatch: linear.Matched == tree.Matched && (plainTimed is null || plainTimed.Value.Matched == linear.Matched),
            AvlInvariantsHold: avl.VerifyInvariants(),
            SortedListLateInsertMicros: Math.Round(listMicros, 2),
            AvlLateInsertMicros: Math.Round(treeMicros, 2));
    }

    // average microseconds per query, after a short untimed warm-up, plus the total matches
    private static (double Micros, long Matched) Time(int queries, Func<int, int> run)
    {
        for (var w = 0; w < Math.Min(20, queries); w++) run(w);

        long matched = 0;
        var started = Stopwatch.GetTimestamp();
        for (var q = 0; q < queries; q++) matched += run(q);
        var elapsed = Stopwatch.GetElapsedTime(started);

        return (elapsed.TotalMicroseconds / queries, matched);
    }
}
