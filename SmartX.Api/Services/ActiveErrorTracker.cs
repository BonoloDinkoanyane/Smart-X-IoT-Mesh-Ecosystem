using SmartX.Api.Models;

// tracks errors that are currently active to prevent the same incident
// from being reported repeatedly during each scan
// Source: Microsoft (n.d.) HashSet<T> Class. Available at:
// https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.hashset-1
// [Accessed: 13 October 2026]
public class ActiveErrorTracker
{
    // stores unique active errors
    private readonly HashSet<ActiveErrorState> _active = new();

    // prevents multiple threads from accessing the tracker at the same time
    private readonly object _lock = new();

    // counts how many duplicate errors have been suppressed
    private long _duplicatesSuppressed;

    public long DuplicatesSuppressed
    {
        // safely returns the number of suppressed duplicate errors
        get { lock (_lock) { return _duplicatesSuppressed; } }
    }

    public bool TryRaise(string deviceId, string kind)
    {
        lock (_lock)
        {
            // adds the error only if it is not already active
            var isNew = _active.Add(new ActiveErrorState(deviceId, kind));

            // counts the error if it has already been raised
            if (!isNew) _duplicatesSuppressed++;

            // returns true for a new error and false for a duplicate
            return isNew;
        }
    }

    public bool Clear(string deviceId, string kind)
    {
        // removes the error and returns whether it was found
        lock (_lock) { return _active.Remove(new ActiveErrorState(deviceId, kind)); }
    }

    public IReadOnlyList<ActiveErrorState> Snapshot()
    {
        // returns a copy of the currently active errors
        lock (_lock) { return _active.ToList(); }
    }
}