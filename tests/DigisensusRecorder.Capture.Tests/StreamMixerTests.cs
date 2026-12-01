using DigisensusRecorder.Capture;

namespace DigisensusRecorder.Capture.Tests;

public class StreamMixerTests
{
    private const int Rate = 1000;

    private sealed class Timeline
    {
        private readonly Dictionary<long, float> samples = [];
        public readonly List<(long Start, int Length)> Blocks = [];

        public void Take(ReadOnlySpan<float> mono, TimeSpan time)
        {
            var start = (long)Math.Round(time.TotalSeconds * Rate);
            Blocks.Add((start, mono.Length));
            for (var index = 0; index < mono.Length; index++)
            {
                Assert.False(samples.ContainsKey(start + index));
                samples[start + index] = mono[index];
            }
        }

        public float At(long index) => samples.GetValueOrDefault(index);

        public int Count => samples.Count;
    }

    private static float[] Filled(int length, float value) => Enumerable.Repeat(value, length).ToArray();

    private static TimeSpan At(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    [Fact]
    public void OneStreamComesOutUnchangedAndInOrder()
    {
        var timeline = new Timeline();
        var mixer = new StreamMixer(timeline.Take, Rate);
        for (var chunk = 0; chunk < 50; chunk++) mixer.Add(1, Filled(20, chunk + 1), At(chunk * 20));
        mixer.Flush();

        Assert.Equal(1000, timeline.Count);
        Assert.Equal(1f, timeline.At(0));
        Assert.Equal(1f, timeline.At(19));
        Assert.Equal(2f, timeline.At(20));
        Assert.Equal(50f, timeline.At(999));
    }

    [Fact]
    public void TwoStreamsAreAddedWhereTheyOverlap()
    {
        var timeline = new Timeline();
        var mixer = new StreamMixer(timeline.Take, Rate);
        for (var chunk = 0; chunk < 20; chunk++)
        {
            mixer.Add(1, Filled(20, 0.25f), At(chunk * 20));
            if (chunk >= 5) mixer.Add(2, Filled(20, 0.5f), At(chunk * 20));
        }
        mixer.Flush();

        Assert.Equal(0.25f, timeline.At(50));
        Assert.Equal(0.75f, timeline.At(100));
        Assert.Equal(0.75f, timeline.At(399));
        Assert.Equal(400, timeline.Count);
    }

    [Fact]
    public void JitterInArrivalTimesLeavesNoHolesOrOverlaps()
    {
        var timeline = new Timeline();
        var mixer = new StreamMixer(timeline.Take, Rate);
        var jitter = new[] { 0, 7, -6, 12, -9, 3, 0, 15, -12, 5 };
        for (var chunk = 0; chunk < 50; chunk++) mixer.Add(1, Filled(20, 1f), At(chunk * 20 + jitter[chunk % jitter.Length]));
        mixer.Flush();

        Assert.Equal(1000, timeline.Count);
        Assert.Equal(1f, timeline.At(0));
        Assert.Equal(1f, timeline.At(999));
    }

    [Fact]
    public void ALongPauseIsSkippedNotFilledWithSilence()
    {
        var timeline = new Timeline();
        var mixer = new StreamMixer(timeline.Take, Rate);
        mixer.Add(1, Filled(20, 1f), At(0));
        mixer.Add(1, Filled(20, 2f), At(600_000));
        mixer.Flush();

        Assert.Equal(40, timeline.Count);
        Assert.Equal(1f, timeline.At(0));
        Assert.Equal(2f, timeline.At(600_000));
        Assert.Equal(2, timeline.Blocks.Count);
    }

    [Fact]
    public void AStreamThatComesBackLateIsPlacedByItsTime()
    {
        var timeline = new Timeline();
        var mixer = new StreamMixer(timeline.Take, Rate);
        mixer.Add(2, Filled(20, 0.5f), At(0));
        for (var chunk = 0; chunk < 50; chunk++) mixer.Add(1, Filled(20, 0.25f), At(chunk * 20));
        mixer.Add(2, Filled(20, 0.5f), At(980));
        mixer.Flush();

        Assert.Equal(0.75f, timeline.At(10));
        Assert.Equal(0.25f, timeline.At(500));
        Assert.Equal(0.75f, timeline.At(990));
    }

    [Fact]
    public void SoundOlderThanWhatWasAlreadyPassedOnIsDropped()
    {
        var timeline = new Timeline();
        var mixer = new StreamMixer(timeline.Take, Rate);
        for (var chunk = 0; chunk < 50; chunk++) mixer.Add(1, Filled(20, 0.25f), At(chunk * 20));
        mixer.Add(2, Filled(20, 0.5f), At(100));
        mixer.Flush();

        Assert.Equal(0.25f, timeline.At(110));
        Assert.Equal(1000, timeline.Count);
    }
}
