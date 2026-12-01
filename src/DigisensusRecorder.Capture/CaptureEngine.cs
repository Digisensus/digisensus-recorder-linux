using DigisensusRecorder.Audio;

namespace DigisensusRecorder.Capture;

public sealed record SpeechStats(double Them, double Me);

public sealed class CaptureEngine : IDisposable
{
    private const string WholeSystemDevice = "@DEFAULT_MONITOR@";
    private static readonly TimeSpan LevelReportInterval = TimeSpan.FromMilliseconds(60);

    private readonly object writerLock = new();
    private readonly object controlLock = new();
    private StereoWriter? writer;
    private ICaptureSource? app;
    private ICaptureSource? microphone;
    private float appPeak;
    private float micPeak;
    private TimeSpan lastLevelReport = AudioTime.Now;

    public Action<float, float>? OnLevels { get; set; }

    public Action<Exception>? OnFailure { get; set; }

    public IReadOnlyList<CaptureStatistics> Statistics
    {
        get
        {
            lock (controlLock)
            {
                return new[] { app, microphone }.OfType<ICaptureSource>().Select(capture => capture.Statistics).ToList();
            }
        }
    }

    public bool RecordsWholeSystem { get; private set; }

    public void Start(AudioSource source, string? microphoneId, string path, bool autoBalance, bool removeCrosstalk,
        bool wholeSystem = false)
    {
        var processor = autoBalance || removeCrosstalk ? new StereoProcessor(autoBalance, removeCrosstalk) : null;
        Start(() => Open(source), wholeSystem, microphoneId, path, processor);
    }

    public void StartTest(string? microphoneId, string path, bool wholeSystem = false)
    {
        var own = (uint)Environment.ProcessId;
        Start(() => new ApplicationCapture("this app", stream => stream.ProcessId == own), wholeSystem, microphoneId, path, null);
    }

    public SpeechStats? Stop()
    {
        lock (controlLock)
        {
            StopSources();
            lock (writerLock)
            {
                if (writer is null) return null;
                var seconds = writer.SpeechSeconds;
                try
                {
                    writer.Finish();
                }
                finally
                {
                    writer.Dispose();
                    writer = null;
                }
                return seconds is { } spoken ? new SpeechStats(spoken.Left, spoken.Right) : null;
            }
        }
    }

    public void Dispose() => Stop();

    private static ICaptureSource Open(AudioSource source)
    {
        var own = (uint)Environment.ProcessId;
        return source switch
        {
            AudioSource.Application application => new ApplicationCapture(
                application.ExecutableName,
                stream => application.ExecutableName.Length > 0
                    ? CallDetector.SameBinary(stream.Binary, application.ExecutableName)
                    : stream.ProcessId == application.ProcessId),
            AudioSource.SystemAudio => new ApplicationCapture("system audio", stream => stream.ProcessId != own),
            _ => throw new ArgumentOutOfRangeException(nameof(source)),
        };
    }

    private void Start(Func<ICaptureSource> openApp, bool wholeSystem, string? microphoneId, string path,
        StereoProcessor? processor)
    {
        lock (controlLock)
        {
            if (writer is not null) throw new InvalidOperationException("A recording is already running.");
            var newWriter = new StereoWriter(path, processor) { OnLevels = ReportLevels };
            lock (writerLock) writer = newWriter;
            try
            {
                microphone = Microphones.Open(microphoneId);
                RecordsWholeSystem = wholeSystem;
                app = wholeSystem ? new DeviceCapture("whole system", WholeSystemDevice) : openApp();
                microphone.Start((mono, time) => Write(mono, time, StereoChannel.Right), Fail);
                app.Start((mono, time) => Write(mono, time, StereoChannel.Left), Fail);
            }
            catch
            {
                StopSources();
                lock (writerLock)
                {
                    writer?.Dispose();
                    writer = null;
                }
                File.Delete(path);
                throw;
            }
        }
    }

    private void StopSources()
    {
        app?.Dispose();
        app = null;
        microphone?.Dispose();
        microphone = null;
    }

    private void Write(ReadOnlySpan<float> mono, TimeSpan time, StereoChannel channel)
    {
        lock (writerLock)
        {
            if (writer is null) return;
            try
            {
                writer.Append(mono, time, channel);
            }
            catch (IOException error)
            {
                writer.Dispose();
                writer = null;
                Fail(error);
            }
        }
    }

    private void Fail(Exception error) => ThreadPool.QueueUserWorkItem(_ => OnFailure?.Invoke(error));

    private void ReportLevels(float appLevel, float micLevel)
    {
        appPeak = MathF.Max(appPeak, appLevel);
        micPeak = MathF.Max(micPeak, micLevel);
        var now = AudioTime.Now;
        if (now - lastLevelReport <= LevelReportInterval) return;
        lastLevelReport = now;
        var levels = (appPeak, micPeak);
        appPeak = 0;
        micPeak = 0;
        OnLevels?.Invoke(levels.appPeak, levels.micPeak);
    }
}
