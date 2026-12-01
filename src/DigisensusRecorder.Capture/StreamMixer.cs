namespace DigisensusRecorder.Capture;

internal sealed class StreamMixer(MonoSamples output, int sampleRate)
{
    private readonly object gate = new();
    private readonly Dictionary<uint, long> ends = [];
    private readonly int tolerance = sampleRate / 10;
    private readonly int held = sampleRate * 3 / 20;
    private TimeSpan? origin;
    private float[] mix = new float[sampleRate];
    private long first;
    private int count;

    public void Add(uint stream, ReadOnlySpan<float> mono, TimeSpan time)
    {
        if (mono.IsEmpty) return;
        lock (gate)
        {
            origin ??= time;
            var expected = Index(time);
            var start = ends.TryGetValue(stream, out var end) && Math.Abs(expected - end) <= tolerance ? end : expected;
            ends[stream] = start + mono.Length;

            if (start - (first + count) > held) Emit(count);
            if (count == 0 && start > first) first = start;
            if (start < first)
            {
                var late = first - start;
                if (late >= mono.Length) return;
                mono = mono[(int)late..];
                start = first;
            }

            var offset = (int)(start - first);
            var needed = offset + mono.Length;
            if (needed > mix.Length) Array.Resize(ref mix, Math.Max(needed, mix.Length * 2));
            if (needed > count)
            {
                mix.AsSpan(count, needed - count).Clear();
                count = needed;
            }
            var target = mix.AsSpan(offset, mono.Length);
            for (var index = 0; index < mono.Length; index++) target[index] += mono[index];

            Emit(count - held);
        }
    }

    public void Remove(uint stream)
    {
        lock (gate) ends.Remove(stream);
    }

    public void Flush()
    {
        lock (gate) Emit(count);
    }

    private long Index(TimeSpan time) =>
        (long)Math.Round((time - origin!.Value).TotalSeconds * sampleRate, MidpointRounding.AwayFromZero);

    private void Emit(int frames)
    {
        if (frames <= 0) return;
        output(mix.AsSpan(0, frames), origin!.Value + TimeSpan.FromSeconds(first / (double)sampleRate));
        mix.AsSpan(frames, count - frames).CopyTo(mix);
        first += frames;
        count -= frames;
    }
}
