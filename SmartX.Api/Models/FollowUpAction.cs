namespace SmartX.Api.Models;

// represents a user action, such as sending a command or searching for a device
// identical records compare equal and can be used as dictionary keys
public record FollowUpAction(string Kind, string Target, string Action, bool TargetState);

public static class FollowUpKinds
{
    public const string Command = "command";
    public const string Search = "search";
}