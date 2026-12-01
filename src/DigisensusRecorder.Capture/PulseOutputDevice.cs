using DigisensusRecorder.Audio;

namespace DigisensusRecorder.Capture;

public sealed class PulseOutputDevice : IAudioDevice
{
    private const int BufferFrames = AudioOutput.MostQueuedFrames;

    private PulseConnection? connection;
    private PulsePlayback? playback;

    public int Capacity => playback?.Capacity ?? BufferFrames;

    public void ThreadStarted()
    {
    }

    public void ThreadEnding()
    {
    }

    public void Open()
    {
        Close();
        try
        {
            connection = PulseConnection.Separate();
            playback = new PulsePlayback(connection, "Playback", AudioOutput.Channels, BufferFrames, corked: true);
        }
        catch (Exception error)
        {
            Close();
            if (AudioFailure.Is(error)) throw Stopped(error);
            throw;
        }
    }

    public void Close()
    {
        playback?.Dispose();
        playback = null;
        connection?.Close();
        connection = null;
    }

    public bool DefaultHasChanged() => false;

    public int QueuedFrames() => Math.Max(0, Capacity - playback!.RoomFrames());

    public void Write(ReadOnlySpan<float> stereo)
    {
        try
        {
            playback!.Write(stereo);
        }
        catch (Exception error) when (AudioFailure.Is(error))
        {
            throw Stopped(error);
        }
    }

    public void Start() => playback!.Cork(false);

    public void Stop() => playback!.Cork(true);

    public void Reset() => playback!.Flush();

    private static IOException Stopped(Exception error) => new(error.Message, error);
}
