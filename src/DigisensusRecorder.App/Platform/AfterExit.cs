using System.ComponentModel;
using System.Diagnostics;

namespace DigisensusRecorder.App;

public static class AfterExit
{
    private static ProcessStartInfo? next;

    public static void Start(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(program) { UseShellExecute = false };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        next = start;
    }

    public static string? Run()
    {
        if (Interlocked.Exchange(ref next, null) is not { } start) return null;
        try
        {
            Process.Start(start)?.Dispose();
            return null;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or IOException)
        {
            return $"could not start {start.FileName}: {error.Message}";
        }
    }
}
