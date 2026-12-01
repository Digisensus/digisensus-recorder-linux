using System.Runtime.InteropServices;

namespace DigisensusRecorder.App;

public static class GraphicalSession
{
    private const string Xlib = "libX11.so.6";

    public static bool IsMissing(TextWriter complaints)
    {
        if (!OperatingSystem.IsLinux() || CanOpenDisplay()) return false;
        complaints.WriteLine(Complaint(Environment.GetEnvironmentVariable("DISPLAY")));
        return true;
    }

    public static string Complaint(string? display) =>
        string.IsNullOrEmpty(display)
            ? $"{AppPaths.AppName} needs a graphical session: no X display is set (DISPLAY is empty). Start it from the desktop."
            : $"{AppPaths.AppName} needs a graphical session: the X display {display} cannot be opened. Start it from the desktop.";

    private static bool CanOpenDisplay()
    {
        try
        {
            _ = XInitThreads();
            var display = XOpenDisplay(0);
            if (display == 0) return false;
            _ = XCloseDisplay(display);
            return true;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            return true;
        }
    }

    [DllImport(Xlib)]
    private static extern int XInitThreads();

    [DllImport(Xlib)]
    private static extern nint XOpenDisplay(nint name);

    [DllImport(Xlib)]
    private static extern int XCloseDisplay(nint display);
}
