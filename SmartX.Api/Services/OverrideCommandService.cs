using System.Diagnostics.CodeAnalysis;
using SmartX.Api.Models;

namespace SmartX.Api.Services;

// issues override commands and reverses them, because the stack only remebers the previous state, not the command itself
// this service applies a command to the device and restores
// the recorded previous state on undo
// both operations share one lock, so the device state and the history can never drift out of step
public class OverrideCommandService
{
    private readonly LiveDeviceRegistry _registry;
    private readonly CommandHistoryStack _history;
    private readonly object _lock = new();
    private readonly PredictiveActionEngine _engine;

    public OverrideCommandService(LiveDeviceRegistry registry, CommandHistoryStack history, PredictiveActionEngine engine)
    {
        _registry = registry;
        _history = history;
        _engine = engine;
    }

    // applies the command to the device, then records it for undo
    public bool TryExecute(string deviceId, string action, bool targetState,
        [NotNullWhen(true)] out OverrideCommand? command)
    {
        lock (_lock)
        {
            command = null;

            if (!_registry.TrySetOverrideState(deviceId, targetState, out var previousState))
            {
                return false;
            }

            command = new OverrideCommand(deviceId, action, previousState, targetState, DateTime.UtcNow);
            _history.Push(command);
            _engine.RecordUserAction(new FollowUpAction(FollowUpKinds.Command, deviceId, action, targetState));
            return true;
        }
    }

    // pops the most recent command and puts the device back to the state it had
    // before that command ran. If the device cannot be restored, the command goes
    // back on the stack so the history is never silently lost.
    public bool TryUndo([NotNullWhen(true)] out OverrideCommand? reverted)
    {
        lock (_lock)
        {
            if (!_history.TryPop(out reverted))
            {
                return false;
            }

            if (_registry.TrySetOverrideState(reverted.DeviceId, reverted.PreviousState, out _))
            {
                return true;
            }

            _history.Push(reverted);
            reverted = null;
            return false;
        }
    }
}