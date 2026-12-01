using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace DigisensusRecorder.Capture;

internal static unsafe partial class XWindows
{
    private const string Xlib = "libX11.so.6";
    private const nint AnyType = 0;
    private const int Success = 0;
    private const int WholeWords = 32;
    private const int Bytes = 8;
    private const nint MostWindows = 4096;
    private const nint LongestTitle = 1024;

    private static readonly Lock Gate = new();
    private static delegate* unmanaged[Cdecl]<nint, nint, int> otherErrors;
    private static bool watchesErrors;
    private static volatile nint asked;

    public static IReadOnlyList<string> Titles(Func<uint, bool> isOwner)
    {
        lock (Gate)
        {
            try
            {
                return Read(isOwner);
            }
            catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
            {
                return [];
            }
        }
    }

    private static IReadOnlyList<string> Read(Func<uint, bool> isOwner)
    {
        _ = XInitThreads();
        var display = XOpenDisplay(0);
        if (display == 0) return [];
        try
        {
            asked = display;
            WatchErrors();
            var clients = XInternAtom(display, "_NET_CLIENT_LIST", 1);
            var owner = XInternAtom(display, "_NET_WM_PID", 1);
            var name = XInternAtom(display, "_NET_WM_NAME", 1);
            if (clients == 0 || owner == 0 || name == 0) return [];
            var titles = new List<string>();
            foreach (var window in Words(display, XDefaultRootWindow(display), clients, MostWindows))
            {
                if (Words(display, window, owner, 1) is not [var processId] || !isOwner((uint)processId)) continue;
                if (Text(display, window, name) is { Length: > 0 } title) titles.Add(title);
            }
            return titles;
        }
        finally
        {
            _ = XSync(display, 0);
            asked = 0;
            _ = XCloseDisplay(display);
        }
    }

    private static void WatchErrors()
    {
        if (watchesErrors) return;
        watchesErrors = true;
        otherErrors = XSetErrorHandler(&OnError);
    }

    private static nint[] Words(nint display, nint window, nint property, nint most)
    {
        if (XGetWindowProperty(display, window, property, 0, most, 0, AnyType, out _, out var format, out var count, out _, out var data) != Success
            || data == 0)
        {
            return [];
        }
        try
        {
            return format == WholeWords ? new ReadOnlySpan<nint>((void*)data, (int)count).ToArray() : [];
        }
        finally
        {
            _ = XFree(data);
        }
    }

    private static string? Text(nint display, nint window, nint property)
    {
        if (XGetWindowProperty(display, window, property, 0, LongestTitle, 0, AnyType, out _, out var format, out var count, out _, out var data) != Success
            || data == 0)
        {
            return null;
        }
        try
        {
            return format == Bytes ? Encoding.UTF8.GetString(new ReadOnlySpan<byte>((void*)data, (int)count)) : null;
        }
        finally
        {
            _ = XFree(data);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnError(nint display, nint error) =>
        display == asked || otherErrors == null ? 0 : otherErrors(display, error);

    [LibraryImport(Xlib)]
    private static partial int XInitThreads();

    [LibraryImport(Xlib)]
    private static partial nint XOpenDisplay(nint name);

    [LibraryImport(Xlib)]
    private static partial int XCloseDisplay(nint display);

    [LibraryImport(Xlib)]
    private static partial int XSync(nint display, int discard);

    [LibraryImport(Xlib)]
    private static partial nint XDefaultRootWindow(nint display);

    [LibraryImport(Xlib, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XInternAtom(nint display, string name, int onlyIfExists);

    [LibraryImport(Xlib)]
    private static partial int XFree(nint data);

    [LibraryImport(Xlib)]
    private static partial delegate* unmanaged[Cdecl]<nint, nint, int> XSetErrorHandler(delegate* unmanaged[Cdecl]<nint, nint, int> handler);

    [LibraryImport(Xlib)]
    private static partial int XGetWindowProperty(
        nint display, nint window, nint property, nint offset, nint length, int delete, nint type,
        out nint actualType, out int actualFormat, out nuint count, out nuint bytesAfter, out nint data);
}
