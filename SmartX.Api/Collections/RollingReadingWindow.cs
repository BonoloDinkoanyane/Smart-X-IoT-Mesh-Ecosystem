namespace SmartX.Api.Collections;

// A fixed-capacity rolling window of recent readings for one sensor
public class RollingReadingWindow : IEnumerable<double>
{
    private readonly List<double> _readings = new();
    private readonly int _capacity;
    private readonly object _lock = new();

    public RollingReadingWindow(int capacity)
    {
        _capacity = capacity;
    }

    public int Count
    {
        get { lock (_lock) { return _readings.Count; } }
    }

    public void Add(double value)
    {
        lock (_lock)
        {
            if (_readings.Count >= _capacity)
            {
                _readings.RemoveAt(0); // remove the oldest reading when full
            }

            _readings.Add(value);
        }
    }

    public double Average()
    {
        lock (_lock) { return _readings.Count == 0 ? 0 : _readings.Average(); }
    }

    public double Latest()
    {
        lock (_lock) { return _readings.Count == 0 ? 0 : _readings[^1]; }
    }

    public bool IsAboveThreshold(double threshold)
    {
        lock (_lock) { return _readings.Count > 0 && _readings[^1] >= threshold; }
    }

    // returns the newest readings in chronological order
    // a copy is created under the lock to keep access thread-safe
    public double[] Recent(int count)
    {
        lock (_lock) { return _readings.TakeLast(count).ToArray(); }
    }

    // enumerate a snapshot so the collection can change safely on another thread
    public IEnumerator<double> GetEnumerator() => ((IEnumerable<double>)Recent(int.MaxValue)).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}