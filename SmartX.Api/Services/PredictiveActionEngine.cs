using SmartX.Api.Models;

namespace SmartX.Api.Services;

// learns which user actions usually follow specific alerts and suggests
// those actions when the same alert occurs again. patterns must meet
// the minimum support and confidence requirements before being suggested
public class PredictiveActionEngine
{
    private static readonly TimeSpan AttributionWindow = TimeSpan.FromMinutes(2);
    private const int MinSupport = 2;
    private const double MinConfidence = 0.5;
    private const int MaxRecentTriggers = 50;

    private readonly ActiveErrorTracker _errors;

    // tracks how often each alert occurs
    private readonly Dictionary<ActiveErrorState, int> _triggerCounts = new();

    // maps each alert to its follow-up actions and their occurrence counts
    private readonly Dictionary<ActiveErrorState, Dictionary<FollowUpAction, int>> _followUps = new();

    // stores recent alerts to match them with subsequent user actions
    private readonly List<TriggerEvent> _recentTriggers = new();
    private readonly object _lock = new();

    private sealed class TriggerEvent
    {
        public required ActiveErrorState Trigger { get; init; }
        public required DateTime At { get; init; }

        // prevents the same action from being counted twice for one alert
        public HashSet<FollowUpAction> Credited { get; } = new();
    }

    public PredictiveActionEngine(ActiveErrorTracker errors)
    {
        _errors = errors;
    }

    // records a new alert occurrence without counting duplicate incidents
    public void RecordTrigger(TelemetryAlert alert)
    {
        var trigger = new ActiveErrorState(alert.DeviceId, alert.Kind);

        lock (_lock)
        {
            _triggerCounts[trigger] = _triggerCounts.GetValueOrDefault(trigger) + 1;
            _recentTriggers.Add(new TriggerEvent { Trigger = trigger, At = alert.RaisedAt });

            if (_recentTriggers.Count > MaxRecentTriggers)
            {
                _recentTriggers.RemoveAt(0);
            }
        }
    }

    // matches a user action to the most recent alert within the two-minute window
    public void RecordUserAction(FollowUpAction action)
    {
        var now = DateTime.UtcNow;

        lock (_lock)
        {
            // check the newest alerts first to find the most likely trigger
            for (var i = _recentTriggers.Count - 1; i >= 0; i--)
            {
                var recent = _recentTriggers[i];
                if (now - recent.At > AttributionWindow) continue;

                // only count each action once per alert occurrence
                if (!recent.Credited.Add(action)) return;

                if (!_followUps.TryGetValue(recent.Trigger, out var counts))
                {
                    counts = new Dictionary<FollowUpAction, int>();
                    _followUps[recent.Trigger] = counts;
                }

                counts[action] = counts.GetValueOrDefault(action) + 1;
                return;
            }
        }
    }

    // returns suggested actions for active alerts when their learned patterns
    // meet the minimum support and confidence requirements
    public IReadOnlyList<Insight> GetSuggestedActions()
    {
        var active = _errors.Snapshot(); // gets the currently active errors
        var suggestions = new List<Insight>();

        lock (_lock)
        {
            foreach (var trigger in active)
            {
                if (!_followUps.TryGetValue(trigger, out var counts)) continue;

                var occurrences = _triggerCounts[trigger];

                foreach (var (action, count) in counts)
                {
                    var confidence = (double)count / occurrences;
                    if (count < MinSupport || confidence < MinConfidence) continue;

                    suggestions.Add(new Insight(
                        InsightTypes.SuggestedAction,
                        trigger.DeviceId,
                        Describe(action),
                        $"After {trigger.Kind} on {trigger.DeviceId} you did this {count} of {occurrences} times ({confidence * 100:0}%).",
                        80 + (int)(confidence * 19),
                        action));
                }
            }
        }

        return suggestions;
    }

    // returns all recorded patterns with their occurrence counts and confidence scores
    public IReadOnlyList<LearnedPattern> GetPatterns()
    {
        lock (_lock)
        {
            return _followUps
                .SelectMany(t => t.Value.Select(f => new LearnedPattern(
                    t.Key, f.Key, _triggerCounts[t.Key], f.Value, (double)f.Value / _triggerCounts[t.Key])))
                .OrderByDescending(p => p.Confidence)
                .ToList();
        }
    }

    // creates a readable description of a command or search action
    private static string Describe(FollowUpAction action) =>
        action.Kind == FollowUpKinds.Search
            ? $"Search for '{action.Target}'"
            : $"{action.Action} on {action.Target}: turn {(action.TargetState ? "on" : "off")}";
}