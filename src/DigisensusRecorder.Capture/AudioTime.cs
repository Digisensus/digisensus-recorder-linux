using System.Diagnostics;

namespace DigisensusRecorder.Capture;

internal static class AudioTime
{
    private static readonly double TicksPerCount = (double)TimeSpan.TicksPerSecond / Stopwatch.Frequency;

    public static TimeSpan Now => TimeSpan.FromTicks((long)(Stopwatch.GetTimestamp() * TicksPerCount));

    public static TimeSpan Of(long frames, int sampleRate) => TimeSpan.FromTicks(frames * TimeSpan.TicksPerSecond / sampleRate);
}
