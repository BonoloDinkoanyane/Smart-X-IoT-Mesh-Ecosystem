namespace SmartX.Api.Models;

// represents a dashboard insight
// learned suggestions include an action that the user can apply directly from the UI
public record Insight(string Type, string DeviceId, string Title, 
    string Detail, int Priority, FollowUpAction? SuggestedAction);

public static class InsightTypes
{
    public const string SuggestedAction = "suggested-action";
    public const string Critical = "critical";
    public const string Disconnected = "disconnected";
    public const string ApproachingLimit = "approaching-limit";
    public const string Unstable = "unstable";
}

// represents a learned trigger and follow-up action, including their counts
// and confidence score for diagnostics.
public record LearnedPattern(ActiveErrorState Trigger, FollowUpAction FollowUp, 
    int TriggerOccurrences, int FollowUpCount, double Confidence);