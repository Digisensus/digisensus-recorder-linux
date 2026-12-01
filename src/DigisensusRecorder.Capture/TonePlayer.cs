namespace DigisensusRecorder.Capture;

public sealed class TonePlayer : IDisposable
{
    private const int BufferFrames = Audio.StereoWriter.SampleRate / 10;

    private readonly PulseConnection connection;
    private readonly PulsePlayback playback;
    private readonly object queueLock = new();
    private float[] samples = [];
    private float[] silence = [];
    private int position;
    private bool looping;
    private bool started;

    public TonePlayer()
    {
        connection = PulseConnection.Separate();
        try
        {
            playback = new PulsePlayback(connection, "Sound check", 1, BufferFrames, corked: true, Fill);
        }
        catch
        {
            connection.Close();
            throw;
        }
    }

    public void Start()
    {
        if (started) return;
        started = true;
        playback.Cork(false);
    }

    public void Play(float[] mono, bool looping = false)
    {
        lock (queueLock)
        {
            samples = mono;
            position = 0;
            this.looping = looping;
        }
    }

    public void Stop()
    {
        lock (queueLock)
        {
            samples = [];
            position = 0;
            looping = false;
        }
        if (!started) return;
        started = false;
        playback.Cork(true);
        playback.Flush();
    }

    public void Dispose()
    {
        Stop();
        playback.Dispose();
        connection.Close();
    }

    private void Fill(PulsePlayback stream, int frames)
    {
        while (frames > 0)
        {
            var written = FillOnce(stream, frames);
            if (written == 0) break;
            frames -= written;
        }
    }

    private int FillOnce(PulsePlayback stream, int frames)
    {
        lock (queueLock)
        {
            if (position >= samples.Length && looping) position = 0;
            var ready = Math.Min(frames, samples.Length - position);
            if (ready <= 0)
            {
                if (silence.Length < frames) silence = new float[frames];
                stream.WriteLocked(silence.AsSpan(0, frames));
                return frames;
            }
            stream.WriteLocked(samples.AsSpan(position, ready));
            position += ready;
            return ready;
        }
    }
}
