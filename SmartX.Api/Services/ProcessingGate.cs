namespace SmartX.Api.Services;

// a testing switch for the background processor While paused, readings pile up in
// the queues instead of being processed, so queue depth and priority ordering can be
// observed; not used in production
public class ProcessingGate
{
    private volatile bool _paused;

    public bool IsPaused => _paused;
    public void Pause() => _paused = true;
    public void Resume() => _paused = false;
}
