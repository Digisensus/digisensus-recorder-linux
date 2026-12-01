using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DigisensusRecorder.Audio;

namespace DigisensusRecorder.Capture;

public delegate void MonoSamples(ReadOnlySpan<float> mono, TimeSpan time);

internal sealed unsafe class PulseRecording : IDisposable
{
    private const int FragmentFrames = StereoWriter.SampleRate / 50;

    private readonly PulseConnection connection;
    private readonly MonoSamples onSamples;
    private readonly Action<Exception> onEnded;
    private readonly string name;
    private readonly StreamClock clock = new(StereoWriter.SampleRate);
    private GCHandle self;
    private nint stream;
    private bool ready;

    public PulseRecording(
        PulseConnection connection, string name, string? device, uint? playbackStream, MonoSamples onSamples,
        Action<Exception> onEnded)
    {
        this.connection = connection;
        this.name = name;
        this.onSamples = onSamples;
        this.onEnded = onEnded;
        self = GCHandle.Alloc(this);
        using (connection.Locked())
        {
            var format = SampleSpec.Float(StereoWriter.SampleRate, 1);
            stream = Pulse.pa_stream_new(connection.Context, name, &format, null);
            if (stream == 0)
            {
                self.Free();
                throw new AudioServerException($"Could not open {name}: {Pulse.LastError(connection.Context)}");
            }
            var flags = Pulse.StreamAdjustLatency;
            var waitsUntilReady = playbackStream is null;
            if (playbackStream is { } index)
            {
                Pulse.pa_stream_set_monitor_stream(stream, index);
                flags |= Pulse.StreamDontMove;
            }
            Pulse.pa_stream_set_state_callback(stream, &OnState, GCHandle.ToIntPtr(self));
            Pulse.pa_stream_set_read_callback(stream, &OnRead, GCHandle.ToIntPtr(self));
            var attributes = new BufferAttributes
            {
                MaxLength = BufferAttributes.ServerChooses,
                TargetLength = BufferAttributes.ServerChooses,
                Prebuffer = BufferAttributes.ServerChooses,
                MinimumRequest = BufferAttributes.ServerChooses,
                FragmentSize = FragmentFrames * sizeof(float),
            };
            var connected = Pulse.pa_stream_connect_record(stream, device, &attributes, flags) >= 0;
            var deadline = Environment.TickCount64 + (long)PulseConnection.Patience.TotalMilliseconds;
            while (connected && waitsUntilReady)
            {
                var state = Pulse.pa_stream_get_state(stream);
                if (state == Pulse.StreamReady) break;
                if (state is Pulse.StreamFailed or Pulse.StreamTerminated || !connection.IsAlive
                    || Environment.TickCount64 > deadline)
                {
                    connected = false;
                }
                else
                {
                    Pulse.pa_threaded_mainloop_wait(connection.Loop);
                }
            }
            if (!connected)
            {
                var reason = Pulse.LastError(connection.Context);
                Release();
                throw new AudioServerException($"Could not open {name}: {reason}");
            }
            ready = true;
        }
    }

    public void Dispose()
    {
        using (connection.Locked())
        {
            Release();
        }
    }

    private void Release()
    {
        if (stream == 0) return;
        Pulse.pa_stream_set_state_callback(stream, null, 0);
        Pulse.pa_stream_set_read_callback(stream, null, 0);
        Pulse.pa_stream_disconnect(stream);
        Pulse.pa_stream_unref(stream);
        stream = 0;
        self.Free();
    }

    private void Read()
    {
        var arrival = AudioTime.Now;
        while (true)
        {
            void* data;
            nuint bytes;
            if (Pulse.pa_stream_peek(stream, &data, &bytes) < 0 || bytes == 0) return;
            var frames = (int)(bytes / sizeof(float));
            if (data is not null) onSamples(new ReadOnlySpan<float>(data, frames), clock.Stamp(frames, arrival));
            Pulse.pa_stream_drop(stream);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnState(nint stream, nint userdata)
    {
        var recording = (PulseRecording)GCHandle.FromIntPtr(userdata).Target!;
        Pulse.pa_threaded_mainloop_signal(recording.connection.Loop, 0);
        if (!recording.ready) return;
        if (Pulse.pa_stream_get_state(stream) is Pulse.StreamFailed or Pulse.StreamTerminated)
        {
            var ended = new AudioServerException($"{recording.name} ended.");
            ThreadPool.QueueUserWorkItem(_ => recording.onEnded(ended));
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnRead(nint stream, nuint bytes, nint userdata)
    {
        var recording = (PulseRecording)GCHandle.FromIntPtr(userdata).Target!;
        try
        {
            recording.Read();
        }
        catch (Exception error)
        {
            ThreadPool.QueueUserWorkItem(_ => recording.onEnded(error));
        }
    }
}
