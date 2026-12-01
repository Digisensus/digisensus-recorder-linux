using DigisensusRecorder.Audio;

namespace DigisensusRecorder.Capture;

internal interface ICaptureSource : IDisposable
{
    CaptureStatistics Statistics { get; }

    void Start(MonoSamples onSamples, Action<Exception> onFailure);
}

internal sealed class DeviceCapture(string name, string? device, bool needsMicrophone = false) : ICaptureSource
{
    private static readonly TimeSpan MicrophoneMayComeBackWithin = TimeSpan.FromSeconds(1.5);

    private readonly CaptureCounters counters = new(name);
    private PulseConnection? connection;
    private volatile PulseRecording? recording;
    private Action<Exception>? onFailure;
    private int doubting;
    private int failed;

    public CaptureStatistics Statistics => counters.Snapshot(recording is null ? 0 : 1);

    public void Start(MonoSamples onSamples, Action<Exception> onFailure)
    {
        this.onFailure = onFailure;
        connection = PulseConnection.Shared;
        recording = new PulseRecording(
            connection,
            name,
            device,
            null,
            (mono, time) =>
            {
                counters.Count(mono, time);
                onSamples(mono, time);
            },
            Fail);
        if (needsMicrophone) connection.StreamsChanged += LookForMicrophone;
    }

    public void Dispose()
    {
        if (connection is not null) connection.StreamsChanged -= LookForMicrophone;
        recording?.Dispose();
        recording = null;
    }

    private void LookForMicrophone()
    {
        if (!IsWithoutMicrophone() || Interlocked.Exchange(ref doubting, 1) == 1) return;
        _ = Task.Delay(MicrophoneMayComeBackWithin).ContinueWith(_ =>
        {
            Interlocked.Exchange(ref doubting, 0);
            if (IsWithoutMicrophone()) Fail(new NoMicrophoneException());
        }, TaskScheduler.Default);
    }

    private bool IsWithoutMicrophone()
    {
        try
        {
            return recording is not null && connection is { } server && server.InputDevices().All(input => input.MonitorOfSink is not null);
        }
        catch (Exception error) when (AudioFailure.Is(error))
        {
            return false;
        }
    }

    private void Fail(Exception error)
    {
        if (Interlocked.Exchange(ref failed, 1) == 0) onFailure?.Invoke(error);
    }
}

internal sealed class ApplicationCapture(string name, Func<PlaybackStream, bool> belongs) : ICaptureSource
{
    private readonly object gate = new();
    private readonly CaptureCounters counters = new(name);
    private readonly Dictionary<uint, PulseRecording> taps = [];
    private PulseConnection? connection;
    private StreamMixer? mixer;
    private bool stopped;

    public CaptureStatistics Statistics
    {
        get
        {
            lock (gate) return counters.Snapshot(taps.Count);
        }
    }

    public void Start(MonoSamples onSamples, Action<Exception> onFailure)
    {
        lock (gate)
        {
            connection = PulseConnection.Shared;
            mixer = new StreamMixer(
                (mono, time) =>
                {
                    counters.Count(mono, time);
                    onSamples(mono, time);
                },
                StereoWriter.SampleRate);
            connection.StreamsChanged += Follow;
            Follow();
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (stopped) return;
            stopped = true;
            if (connection is not null) connection.StreamsChanged -= Follow;
            foreach (var tap in taps.Values) tap.Dispose();
            taps.Clear();
        }
        mixer?.Flush();
    }

    private void Follow()
    {
        lock (gate)
        {
            if (stopped || connection is null || mixer is null) return;
            var playing = connection.PlaybackStreams()
                .Where(stream => !stream.Corked && belongs(stream))
                .ToDictionary(stream => stream.Index);
            foreach (var gone in taps.Keys.Where(index => !playing.ContainsKey(index)).ToList()) Close(gone);
            if (playing.Keys.All(taps.ContainsKey)) return;
            var monitors = connection.InputDevices()
                .Where(input => input.MonitorOfSink is not null)
                .ToDictionary(input => input.MonitorOfSink!.Value, input => input.Name);
            foreach (var stream in playing.Values.Where(stream => !taps.ContainsKey(stream.Index)))
            {
                var index = stream.Index;
                try
                {
                    taps[index] = new PulseRecording(
                        connection,
                        name,
                        monitors.GetValueOrDefault(stream.Sink),
                        index,
                        (mono, time) => mixer.Add(index, mono, time),
                        _ => TapEnded(index));
                }
                catch (AudioServerException)
                {
                }
            }
        }
    }

    private void TapEnded(uint index)
    {
        lock (gate)
        {
            if (stopped) return;
            Close(index);
        }
        try
        {
            Follow();
        }
        catch (Exception error) when (AudioFailure.Is(error))
        {
        }
    }

    private void Close(uint index)
    {
        if (!taps.Remove(index, out var tap)) return;
        tap.Dispose();
        mixer?.Remove(index);
    }
}
