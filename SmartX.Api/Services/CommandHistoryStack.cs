using System.Diagnostics.CodeAnalysis;
using SmartX.Api.Models;

namespace SmartX.Api.Services;

// LIFO record of manual override commands, newest on top. It stores history
// only
// Applying and reversing commands is OverrideCommandService's job
// Source: Microsoft (n.d.) Stack<T> Class. Available at:
// https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.stack-1
// [Accessed: 13 October 2026]
public class CommandHistoryStack
{
    // stores the history of manual override commands
    private readonly Stack<OverrideCommand> _history = new();

    // prevents multiple threads from accessing the stack at the same time
    private readonly object _lock = new();

    // prevents multiple threads from accessing the stack at the same time
    public void Push(OverrideCommand command)
    {
        lock (_lock) { _history.Push(command); }
    }

    // safely removes the most recent command from the stack
    public bool TryPop([MaybeNullWhen(false)] out OverrideCommand command)
    {
        lock (_lock) { return _history.TryPop(out command); }
    }

    // returns a copy of the command history, with the newest commands first
    public IReadOnlyList<OverrideCommand> Snapshot()
    {
        lock (_lock) { return _history.ToArray(); }
    }
}