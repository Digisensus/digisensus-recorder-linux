using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DigisensusRecorder.Audio;

namespace DigisensusRecorder.Capture;

internal sealed unsafe class PulsePlayback : IDisposable
{
    private readonly PulseConnection connection;
    private readonly int channels;
    private GCHandle self;
    private readonly Action<PulsePlayback, int>? onRoom;
    private nint stream;

    public int Capacity { get; }

    public PulsePlayback(
        PulseConnection connection, string name, int channels, int bufferFrames, bool corked, Action<PulsePlayback, int>? onRoom = null)
    {
        this.connection = connection;
        this.channels = channels;
        this.onRoom = onRoom;
        self = GCHandle.Alloc(this);
        using (connection.Locked())
        {
            var format = SampleSpec.Float(StereoWriter.SampleRate, channels);
            stream = Pulse.pa_stream_new(connection.Context, name, &format, null);
            if (stream == 0)
            {
                self.Free();
                throw new AudioServerException($"Could not open {name}: {Pulse.LastError(connection.Context)}");
            }
            Pulse.pa_stream_set_state_callback(stream, &OnState, GCHandle.ToIntPtr(self));
            Pulse.pa_stream_set_write_callback(stream, &OnWrite, GCHandle.ToIntPtr(self));
            var attributes = new BufferAttributes
            {
                MaxLength = BufferAttributes.ServerChooses,
                TargetLength = (uint)(bufferFrames * FrameBytes),
                Prebuffer = 0,
                MinimumRequest = BufferAttributes.ServerChooses,
                FragmentSize = BufferAttributes.ServerChooses,
            };
            var flags = Pulse.StreamAdjustLatency | (corked ? Pulse.StreamStartCorked : 0);
            var connected = Pulse.pa_stream_connect_playback(stream, null, &attributes, flags, null, 0) >= 0;
            var deadline = Environment.TickCount64 + (long)PulseConnection.Patience.TotalMilliseconds;
            while (connected)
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
            var granted = Pulse.pa_stream_get_buffer_attr(stream);
            Capacity = granted is null ? bufferFrames : (int)(granted->TargetLength / FrameBytes);
        }
    }

    private int FrameBytes => channels * sizeof(float);

    public int RoomFrames()
    {
        using (connection.Locked())
        {
            return stream == 0 ? 0 : Room();
        }
    }

    public void Write(ReadOnlySpan<float> interleaved)
    {
        using (connection.Locked())
        {
            WriteLocked(interleaved);
        }
    }

    public void WriteLocked(ReadOnlySpan<float> interleaved)
    {
        if (stream == 0 || interleaved.IsEmpty) return;
        fixed (float* data = interleaved)
        {
            if (Pulse.pa_stream_write(stream, data, (nuint)(interleaved.Length * sizeof(float)), 0, 0, 0) < 0)
            {
                throw new AudioServerException("Playback stopped: " + Pulse.LastError(connection.Context));
            }
        }
    }

    public void Cork(bool cork)
    {
        using (connection.Locked())
        {
            if (stream == 0) return;
            var operation = Pulse.pa_stream_cork(stream, cork ? 1 : 0, 0, 0);
            if (operation != 0) Pulse.pa_operation_unref(operation);
        }
    }

    public void Flush()
    {
        using (connection.Locked())
        {
            if (stream == 0) return;
            var operation = Pulse.pa_stream_flush(stream, 0, 0);
            if (operation != 0) Pulse.pa_operation_unref(operation);
        }
    }

    public void Dispose()
    {
        using (connection.Locked())
        {
            Release();
        }
    }

    private int Room()
    {
        var bytes = Pulse.pa_stream_writable_size(stream);
        return bytes == nuint.MaxValue ? 0 : (int)(bytes / (nuint)FrameBytes);
    }

    private void Release()
    {
        if (stream == 0) return;
        Pulse.pa_stream_set_state_callback(stream, null, 0);
        Pulse.pa_stream_set_write_callback(stream, null, 0);
        Pulse.pa_stream_disconnect(stream);
        Pulse.pa_stream_unref(stream);
        stream = 0;
        self.Free();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnState(nint stream, nint userdata)
    {
        var playback = (PulsePlayback)GCHandle.FromIntPtr(userdata).Target!;
        Pulse.pa_threaded_mainloop_signal(playback.connection.Loop, 0);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnWrite(nint stream, nuint bytes, nint userdata)
    {
        var playback = (PulsePlayback)GCHandle.FromIntPtr(userdata).Target!;
        try
        {
            if (playback.stream != 0) playback.onRoom?.Invoke(playback, playback.Room());
        }
        catch (Exception)
        {
        }
    }
}
