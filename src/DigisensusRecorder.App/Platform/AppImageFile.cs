using System.Runtime.InteropServices;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class AppImageFile(string path)
{
    private const int WriteAccess = 2;
    private const UnixFileMode Runnable = UnixFileMode.UserExecute | UnixFileMode.UserRead;
    private const int MachineOffset = 18;
    private const int X64Machine = 0x3E;
    private const int Arm64Machine = 0xB7;
    private static readonly byte[] ElfMagic = [0x7F, (byte)'E', (byte)'L', (byte)'F'];

    public static AppImageFile? Current { get; } = AppImageRun.Current is { } run ? new AppImageFile(run.Image) : null;

    public string Path { get; } = path;

    public string Incoming { get; } =
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path) ?? "", $".{System.IO.Path.GetFileName(path)}.update");

    public bool CanBeReplaced =>
        File.Exists(Path) && System.IO.Path.GetDirectoryName(Path) is { Length: > 0 } folder && IsWritable(folder) && IsWritable(Path);

    public static string? ProcessorOf(string path)
    {
        Span<byte> header = stackalloc byte[MachineOffset + 2];
        using var file = File.OpenRead(path);
        if (file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length) return null;
        if (!header[..ElfMagic.Length].SequenceEqual(ElfMagic)) return null;
        return (header[MachineOffset] | header[MachineOffset + 1] << 8) switch
        {
            X64Machine => AppRelease.X64,
            Arm64Machine => AppRelease.Arm64,
            _ => null,
        };
    }

    public void ReplaceWith(string source, Func<string, bool> isGenuine)
    {
        try
        {
            Copy(source, Incoming);
            if (!isGenuine(Incoming)) throw new UpdateRefused("The copied update did not pass its checks.");
            File.SetUnixFileMode(Incoming, File.GetUnixFileMode(Path) | Runnable);
            File.Move(Incoming, Path, overwrite: true);
        }
        finally
        {
            File.Delete(Incoming);
        }
    }

    public void RemoveLeftovers()
    {
        try
        {
            File.Delete(Incoming);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void Copy(string source, string target)
    {
        File.Delete(target);
        using var from = File.OpenRead(source);
        using var to = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        from.CopyTo(to);
        to.Flush(flushToDisk: true);
    }

    private static bool IsWritable(string path)
    {
        try
        {
            return access(path, WriteAccess) == 0;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int access([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int mode);
}
