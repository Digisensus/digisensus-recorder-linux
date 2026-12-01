using Avalonia;
using Avalonia.Controls;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public static class Program
{
    [STAThread]
    public static int Main(string[] arguments)
    {
        if (GraphicalSession.IsMissing(Console.Error)) return 1;
        var code = BuildAvaloniaApp().StartWithClassicDesktopLifetime(arguments, ShutdownMode.OnExplicitShutdown);
        if (AfterExit.Run() is { } failure) new FileLog(AppPaths.Log).Write($"restart: {failure}");
        return code;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<RecorderApplication>()
            .UsePlatformDetect()
            .With(new X11PlatformOptions { WmClass = AppPaths.AppId })
            .WithInterFont();
}
