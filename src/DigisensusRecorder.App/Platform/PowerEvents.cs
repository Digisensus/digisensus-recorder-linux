namespace DigisensusRecorder.App;

public sealed class PowerEvents : IDisposable
{
    private static readonly TimeSpan Beat = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MissedBeats = TimeSpan.FromSeconds(30);

    private readonly Timer timer;
    private DateTime lastBeat = DateTime.UtcNow;

    public PowerEvents() => timer = new Timer(_ => Check(), null, Beat, Beat);

    public event Action? Resumed;

    public void Dispose() => timer.Dispose();

    private void Check()
    {
        var now = DateTime.UtcNow;
        var slept = now - lastBeat > MissedBeats;
        lastBeat = now;
        if (slept) Resumed?.Invoke();
    }
}
