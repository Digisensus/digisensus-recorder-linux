using System.Runtime.InteropServices;

namespace DigisensusRecorder.Capture;

[StructLayout(LayoutKind.Sequential)]
internal struct SampleSpec
{
    public const int Float32LittleEndian = 5;

    public int Format;
    public uint Rate;
    public byte Channels;

    public static SampleSpec Float(int rate, int channels) =>
        new() { Format = Float32LittleEndian, Rate = (uint)rate, Channels = (byte)channels };
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ChannelMap
{
    public byte Channels;
    public fixed int Positions[32];
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ChannelVolumes
{
    public byte Channels;
    public fixed uint Values[32];
}

[StructLayout(LayoutKind.Sequential)]
internal struct BufferAttributes
{
    public const uint ServerChooses = uint.MaxValue;

    public uint MaxLength;
    public uint TargetLength;
    public uint Prebuffer;
    public uint MinimumRequest;
    public uint FragmentSize;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SinkInputInfo
{
    public uint Index;
    public byte* Name;
    public uint OwnerModule;
    public uint Client;
    public uint Sink;
    public SampleSpec SampleSpec;
    public ChannelMap ChannelMap;
    public ChannelVolumes Volume;
    public ulong BufferMicroseconds;
    public ulong SinkMicroseconds;
    public byte* ResampleMethod;
    public byte* Driver;
    public int Mute;
    public nint Properties;
    public int Corked;
    public int HasVolume;
    public int VolumeWritable;
    public nint Format;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SourceOutputInfo
{
    public uint Index;
    public byte* Name;
    public uint OwnerModule;
    public uint Client;
    public uint Source;
    public SampleSpec SampleSpec;
    public ChannelMap ChannelMap;
    public ulong BufferMicroseconds;
    public ulong SourceMicroseconds;
    public byte* ResampleMethod;
    public byte* Driver;
    public nint Properties;
    public int Corked;
    public ChannelVolumes Volume;
    public int Mute;
    public int HasVolume;
    public int VolumeWritable;
    public nint Format;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SourceInfo
{
    public byte* Name;
    public uint Index;
    public byte* Description;
    public SampleSpec SampleSpec;
    public ChannelMap ChannelMap;
    public uint OwnerModule;
    public ChannelVolumes Volume;
    public int Mute;
    public uint MonitorOfSink;
    public byte* MonitorOfSinkName;
    public ulong Latency;
    public byte* Driver;
    public int Flags;
    public nint Properties;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ServerInfo
{
    public byte* UserName;
    public byte* HostName;
    public byte* ServerVersion;
    public byte* ServerName;
    public SampleSpec SampleSpec;
    public byte* DefaultSinkName;
    public byte* DefaultSourceName;
    public uint Cookie;
    public ChannelMap ChannelMap;
}

internal static unsafe partial class Pulse
{
    private const string Library = "libpulse.so.0";

    public const uint InvalidIndex = uint.MaxValue;

    public const int ContextReady = 4;
    public const int ContextFailed = 5;
    public const int ContextTerminated = 6;

    public const int StreamReady = 2;
    public const int StreamFailed = 3;
    public const int StreamTerminated = 4;

    public const int OperationRunning = 0;

    public const int StreamStartCorked = 0x1;
    public const int StreamInterpolateTiming = 0x2;
    public const int StreamAutoTimingUpdate = 0x8;
    public const int StreamDontMove = 0x200;
    public const int StreamPeakDetect = 0x800;
    public const int StreamAdjustLatency = 0x2000;

    public const int SubscribeSource = 0x2;
    public const int SubscribeSinkInput = 0x4;
    public const int SubscribeSourceOutput = 0x8;
    public const int SubscribeServer = 0x80;

    [LibraryImport(Library)]
    public static partial nint pa_threaded_mainloop_new();

    [LibraryImport(Library)]
    public static partial int pa_threaded_mainloop_start(nint loop);

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_stop(nint loop);

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_free(nint loop);

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_lock(nint loop);

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_unlock(nint loop);

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_wait(nint loop);

    [LibraryImport(Library)]
    public static partial void pa_threaded_mainloop_signal(nint loop, int waitForAccept);

    [LibraryImport(Library)]
    public static partial nint pa_threaded_mainloop_get_api(nint loop);

    [LibraryImport(Library)]
    public static partial nint pa_proplist_new();

    [LibraryImport(Library)]
    public static partial void pa_proplist_free(nint properties);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int pa_proplist_sets(nint properties, string key, string value);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial byte* pa_proplist_gets(nint properties, string key);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint pa_context_new_with_proplist(nint api, string name, nint properties);

    [LibraryImport(Library)]
    public static partial int pa_context_connect(nint context, byte* server, int flags, nint spawnApi);

    [LibraryImport(Library)]
    public static partial void pa_context_disconnect(nint context);

    [LibraryImport(Library)]
    public static partial void pa_context_unref(nint context);

    [LibraryImport(Library)]
    public static partial int pa_context_get_state(nint context);

    [LibraryImport(Library)]
    public static partial int pa_context_errno(nint context);

    [LibraryImport(Library)]
    public static partial byte* pa_strerror(int error);

    [LibraryImport(Library)]
    public static partial void pa_context_set_state_callback(
        nint context, delegate* unmanaged[Cdecl]<nint, nint, void> callback, nint userdata);

    [LibraryImport(Library)]
    public static partial void pa_context_set_subscribe_callback(
        nint context, delegate* unmanaged[Cdecl]<nint, int, uint, nint, void> callback, nint userdata);

    [LibraryImport(Library)]
    public static partial nint pa_context_subscribe(nint context, int mask, nint callback, nint userdata);

    [LibraryImport(Library)]
    public static partial nint pa_context_get_sink_input_info_list(
        nint context, delegate* unmanaged[Cdecl]<nint, SinkInputInfo*, int, nint, void> callback, nint userdata);

    [LibraryImport(Library)]
    public static partial nint pa_context_get_source_output_info_list(
        nint context, delegate* unmanaged[Cdecl]<nint, SourceOutputInfo*, int, nint, void> callback, nint userdata);

    [LibraryImport(Library)]
    public static partial nint pa_context_get_source_info_list(
        nint context, delegate* unmanaged[Cdecl]<nint, SourceInfo*, int, nint, void> callback, nint userdata);

    [LibraryImport(Library)]
    public static partial nint pa_context_get_server_info(
        nint context, delegate* unmanaged[Cdecl]<nint, ServerInfo*, nint, void> callback, nint userdata);

    [LibraryImport(Library)]
    public static partial int pa_operation_get_state(nint operation);

    [LibraryImport(Library)]
    public static partial void pa_operation_cancel(nint operation);

    [LibraryImport(Library)]
    public static partial void pa_operation_unref(nint operation);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint pa_stream_new(nint context, string name, SampleSpec* sampleSpec, ChannelMap* map);

    [LibraryImport(Library)]
    public static partial void pa_stream_unref(nint stream);

    [LibraryImport(Library)]
    public static partial int pa_stream_get_state(nint stream);

    [LibraryImport(Library)]
    public static partial int pa_stream_set_monitor_stream(nint stream, uint sinkInputIndex);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int pa_stream_connect_record(nint stream, string? device, BufferAttributes* attributes, int flags);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int pa_stream_connect_playback(
        nint stream, string? device, BufferAttributes* attributes, int flags, ChannelVolumes* volume, nint syncStream);

    [LibraryImport(Library)]
    public static partial int pa_stream_disconnect(nint stream);

    [LibraryImport(Library)]
    public static partial void pa_stream_set_state_callback(
        nint stream, delegate* unmanaged[Cdecl]<nint, nint, void> callback, nint userdata);

    [LibraryImport(Library)]
    public static partial void pa_stream_set_read_callback(
        nint stream, delegate* unmanaged[Cdecl]<nint, nuint, nint, void> callback, nint userdata);

    [LibraryImport(Library)]
    public static partial void pa_stream_set_write_callback(
        nint stream, delegate* unmanaged[Cdecl]<nint, nuint, nint, void> callback, nint userdata);

    [LibraryImport(Library)]
    public static partial int pa_stream_peek(nint stream, void** data, nuint* bytes);

    [LibraryImport(Library)]
    public static partial int pa_stream_drop(nint stream);

    [LibraryImport(Library)]
    public static partial nuint pa_stream_readable_size(nint stream);

    [LibraryImport(Library)]
    public static partial nuint pa_stream_writable_size(nint stream);

    [LibraryImport(Library)]
    public static partial int pa_stream_write(nint stream, void* data, nuint bytes, nint free, long offset, int seek);

    [LibraryImport(Library)]
    public static partial nint pa_stream_cork(nint stream, int cork, nint callback, nint userdata);

    [LibraryImport(Library)]
    public static partial nint pa_stream_flush(nint stream, nint callback, nint userdata);

    [LibraryImport(Library)]
    public static partial BufferAttributes* pa_stream_get_buffer_attr(nint stream);

    public static string Text(byte* text) => text is null ? "" : Marshal.PtrToStringUTF8((nint)text) ?? "";

    public static string Property(nint properties, string key) =>
        properties == 0 ? "" : Text(pa_proplist_gets(properties, key));

    public static string LastError(nint context) => Text(pa_strerror(pa_context_errno(context)));
}

public sealed class AudioServerException(string message) : Exception(message);
