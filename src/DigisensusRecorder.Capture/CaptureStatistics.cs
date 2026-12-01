namespace DigisensusRecorder.Capture;

public sealed record CaptureStatistics(
    string Name,
    int SampleRate,
    int Streams,
    long Packets,
    long Frames,
    TimeSpan? FirstTime,
    TimeSpan? LastTime,
    float Peak,
    TimeSpan LongestGap,
    TimeSpan LongestGapAt);

internal sealed class CaptureCounters(string name)
{
    private readonly object gate = new();
    private long packets;
    private long frames;
    private TimeSpan? first;
    private TimeSpan? last;
    private float peak;
    private TimeSpan longestGap;
    private TimeSpan longestGapAt;

    public void Count(ReadOnlySpan<float> mono, TimeSpan time)
    {
        var loudest = 0f;
        foreach (var sample in mono) loudest = MathF.Max(loudest, MathF.Abs(sample));
        lock (gate)
        {
            packets++;
            frames += mono.Length;
            first ??= time;
            if (last is { } previous && time - previous > longestGap)
            {
                longestGap = time - previous;
                longestGapAt = time - first.Value;
            }
            last = time + AudioTime.Of(mono.Length, Audio.StereoWriter.SampleRate);
            peak = MathF.Max(peak, loudest);
        }
    }

    public CaptureStatistics Snapshot(int streams)
    {
        lock (gate)
        {
            return new CaptureStatistics(
                name, Audio.StereoWriter.SampleRate, streams, packets, frames, first, last, peak, longestGap, longestGapAt);
        }
    }
}
