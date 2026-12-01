namespace DigisensusRecorder.Capture;

internal sealed class StreamClock(int sampleRate)
{
    private static readonly TimeSpan Slack = TimeSpan.FromMilliseconds(500);

    private TimeSpan? end;

    public TimeSpan Stamp(int frames, TimeSpan arrival)
    {
        var length = AudioTime.Of(frames, sampleRate);
        if (end is not { } expected || (expected + length - arrival).Duration() > Slack) end = arrival - length;
        var start = end.Value;
        end = start + length;
        return start;
    }
}
