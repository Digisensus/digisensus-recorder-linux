using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DigisensusRecorder.Capture;

public sealed record PlaybackStream(
    uint Index, uint Sink, uint ProcessId, string Binary, string ApplicationName, string MediaName, bool Corked);

public sealed record RecordingStream(
    uint Index, uint Source, uint ProcessId, string Binary, string ApplicationName, string MediaName, bool Corked);

public sealed record InputDevice(uint Index, string Name, string Description, uint? MonitorOfSink);

public sealed record AudioServer(string Name, string Version, string DefaultOutput, string DefaultInput);

internal sealed unsafe class PulseConnection
{
    private static readonly object SharedLock = new();
    private static PulseConnection? shared;

    private sealed class Collector<T>(nint loop)
    {
        public readonly nint Loop = loop;
        public readonly List<T> Items = [];
    }

    private readonly nint loop;
    private readonly nint context;
    private GCHandle self;
    private readonly Timer wakeWaiters;
    private int changeScheduled;

    public event Action? StreamsChanged;

    public static PulseConnection Shared
    {
        get
        {
            lock (SharedLock)
            {
                if (shared is null || !shared.IsAlive)
                {
                    shared?.Abandon();
                    shared = new PulseConnection();
                }
                return shared;
            }
        }
    }

    public nint Context => context;

    public nint Loop => loop;

    public bool IsAlive => Pulse.pa_context_get_state(context) == Pulse.ContextReady;

    public static TimeSpan Patience { get; } = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan WakeInterval = TimeSpan.FromMilliseconds(100);

    private PulseConnection()
    {
        loop = Pulse.pa_threaded_mainloop_new();
        if (loop == 0) throw new AudioServerException("The sound system could not be started.");
        var properties = Pulse.pa_proplist_new();
        Pulse.pa_proplist_sets(properties, "application.name", "Digisensus Recorder");
        Pulse.pa_proplist_sets(properties, "application.id", "com.digisensus.recorder");
        Pulse.pa_proplist_sets(properties, "application.icon_name", "com.digisensus.recorder");
        context = Pulse.pa_context_new_with_proplist(Pulse.pa_threaded_mainloop_get_api(loop), "Digisensus Recorder", properties);
        Pulse.pa_proplist_free(properties);
        self = GCHandle.Alloc(this);
        wakeWaiters = new Timer(_ => Pulse.pa_threaded_mainloop_signal(loop, 0), null, WakeInterval, WakeInterval);
        Pulse.pa_context_set_state_callback(context, &OnContextState, GCHandle.ToIntPtr(self));
        try
        {
            Connect();
        }
        catch
        {
            Close();
            throw;
        }
    }

    private void Connect()
    {
        Pulse.pa_threaded_mainloop_lock(loop);
        var deadline = Environment.TickCount64 + (long)Patience.TotalMilliseconds;
        try
        {
            if (Pulse.pa_threaded_mainloop_start(loop) < 0 || Pulse.pa_context_connect(context, null, 0, 0) < 0)
            {
                throw new AudioServerException("No sound server answered: " + Pulse.LastError(context));
            }
            while (true)
            {
                var state = Pulse.pa_context_get_state(context);
                if (state == Pulse.ContextReady) break;
                if (state is Pulse.ContextFailed or Pulse.ContextTerminated || Environment.TickCount64 > deadline)
                {
                    throw new AudioServerException("No sound server answered: " + Pulse.LastError(context));
                }
                Pulse.pa_threaded_mainloop_wait(loop);
            }
            Pulse.pa_context_set_subscribe_callback(context, &OnSubscription, GCHandle.ToIntPtr(self));
            var subscribing = Pulse.pa_context_subscribe(
                context,
                Pulse.SubscribeSinkInput | Pulse.SubscribeSourceOutput | Pulse.SubscribeSource | Pulse.SubscribeServer,
                0,
                0);
            if (subscribing != 0) Pulse.pa_operation_unref(subscribing);
        }
        finally
        {
            Pulse.pa_threaded_mainloop_unlock(loop);
        }
    }

    public LoopLock Locked() => new(loop);

    public IReadOnlyList<PlaybackStream> PlaybackStreams()
    {
        var collector = new Collector<PlaybackStream>(loop);
        var handle = GCHandle.Alloc(collector);
        try
        {
            using (Locked())
            {
                Complete(Pulse.pa_context_get_sink_input_info_list(context, &OnSinkInput, GCHandle.ToIntPtr(handle)));
            }
        }
        finally
        {
            handle.Free();
        }
        return collector.Items;
    }

    public IReadOnlyList<RecordingStream> RecordingStreams()
    {
        var collector = new Collector<RecordingStream>(loop);
        var handle = GCHandle.Alloc(collector);
        try
        {
            using (Locked())
            {
                Complete(Pulse.pa_context_get_source_output_info_list(context, &OnSourceOutput, GCHandle.ToIntPtr(handle)));
            }
        }
        finally
        {
            handle.Free();
        }
        return collector.Items;
    }

    public IReadOnlyList<InputDevice> InputDevices()
    {
        var collector = new Collector<InputDevice>(loop);
        var handle = GCHandle.Alloc(collector);
        try
        {
            using (Locked())
            {
                Complete(Pulse.pa_context_get_source_info_list(context, &OnSource, GCHandle.ToIntPtr(handle)));
            }
        }
        finally
        {
            handle.Free();
        }
        return collector.Items;
    }

    public AudioServer Server()
    {
        var collector = new Collector<AudioServer>(loop);
        var handle = GCHandle.Alloc(collector);
        try
        {
            using (Locked())
            {
                Complete(Pulse.pa_context_get_server_info(context, &OnServer, GCHandle.ToIntPtr(handle)));
            }
        }
        finally
        {
            handle.Free();
        }
        return collector.Items.FirstOrDefault() ?? throw new AudioServerException("The sound server did not describe itself.");
    }

    public void Complete(nint operation)
    {
        if (operation == 0) throw new AudioServerException("The sound server refused: " + Pulse.LastError(context));
        var deadline = Environment.TickCount64 + (long)Patience.TotalMilliseconds;
        try
        {
            while (Pulse.pa_operation_get_state(operation) == Pulse.OperationRunning)
            {
                if (!IsAlive || Environment.TickCount64 > deadline)
                {
                    Pulse.pa_operation_cancel(operation);
                    throw new AudioServerException("The sound server went away.");
                }
                Pulse.pa_threaded_mainloop_wait(loop);
            }
        }
        finally
        {
            Pulse.pa_operation_unref(operation);
        }
    }

    public static PulseConnection Separate() => new();

    public void Close()
    {
        StopWaking();
        using (Locked())
        {
            Pulse.pa_context_set_subscribe_callback(context, null, 0);
            Pulse.pa_context_set_state_callback(context, null, 0);
            Pulse.pa_context_disconnect(context);
        }
        Pulse.pa_threaded_mainloop_stop(loop);
        Pulse.pa_context_unref(context);
        Pulse.pa_threaded_mainloop_free(loop);
        self.Free();
    }

    private void Abandon()
    {
        StopWaking();
        using (Locked())
        {
            Pulse.pa_context_set_subscribe_callback(context, null, 0);
            Pulse.pa_context_disconnect(context);
        }
    }

    private void StopWaking()
    {
        using var stopped = new ManualResetEvent(false);
        if (wakeWaiters.Dispose(stopped)) stopped.WaitOne();
    }

    private void ScheduleChange()
    {
        if (Interlocked.Exchange(ref changeScheduled, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Interlocked.Exchange(ref changeScheduled, 0);
            try
            {
                StreamsChanged?.Invoke();
            }
            catch (Exception error) when (AudioFailure.Is(error))
            {
            }
        });
    }

    private static uint ProcessId(nint properties) =>
        uint.TryParse(Pulse.Property(properties, "application.process.id"), out var id) ? id : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnContextState(nint context, nint userdata)
    {
        var connection = (PulseConnection)GCHandle.FromIntPtr(userdata).Target!;
        Pulse.pa_threaded_mainloop_signal(connection.loop, 0);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSubscription(nint context, int kind, uint index, nint userdata)
    {
        var connection = (PulseConnection)GCHandle.FromIntPtr(userdata).Target!;
        connection.ScheduleChange();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSinkInput(nint context, SinkInputInfo* info, int end, nint userdata)
    {
        var collector = (Collector<PlaybackStream>)GCHandle.FromIntPtr(userdata).Target!;
        if (end != 0 || info is null)
        {
            Pulse.pa_threaded_mainloop_signal(collector.Loop, 0);
            return;
        }
        collector.Items.Add(new PlaybackStream(
            info->Index,
            info->Sink,
            ProcessId(info->Properties),
            Pulse.Property(info->Properties, "application.process.binary"),
            Pulse.Property(info->Properties, "application.name"),
            Pulse.Text(info->Name),
            info->Corked != 0));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSourceOutput(nint context, SourceOutputInfo* info, int end, nint userdata)
    {
        var collector = (Collector<RecordingStream>)GCHandle.FromIntPtr(userdata).Target!;
        if (end != 0 || info is null)
        {
            Pulse.pa_threaded_mainloop_signal(collector.Loop, 0);
            return;
        }
        collector.Items.Add(new RecordingStream(
            info->Index,
            info->Source,
            ProcessId(info->Properties),
            Pulse.Property(info->Properties, "application.process.binary"),
            Pulse.Property(info->Properties, "application.name"),
            Pulse.Text(info->Name),
            info->Corked != 0));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSource(nint context, SourceInfo* info, int end, nint userdata)
    {
        var collector = (Collector<InputDevice>)GCHandle.FromIntPtr(userdata).Target!;
        if (end != 0 || info is null)
        {
            Pulse.pa_threaded_mainloop_signal(collector.Loop, 0);
            return;
        }
        collector.Items.Add(new InputDevice(
            info->Index,
            Pulse.Text(info->Name),
            Pulse.Text(info->Description),
            info->MonitorOfSink == Pulse.InvalidIndex ? null : info->MonitorOfSink));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnServer(nint context, ServerInfo* info, nint userdata)
    {
        var collector = (Collector<AudioServer>)GCHandle.FromIntPtr(userdata).Target!;
        if (info is not null)
        {
            collector.Items.Add(new AudioServer(
                Pulse.Text(info->ServerName),
                Pulse.Text(info->ServerVersion),
                Pulse.Text(info->DefaultSinkName),
                Pulse.Text(info->DefaultSourceName)));
        }
        Pulse.pa_threaded_mainloop_signal(collector.Loop, 0);
    }
}

internal readonly struct LoopLock : IDisposable
{
    private readonly nint loop;

    public LoopLock(nint loop)
    {
        this.loop = loop;
        Pulse.pa_threaded_mainloop_lock(loop);
    }

    public void Dispose() => Pulse.pa_threaded_mainloop_unlock(loop);
}
