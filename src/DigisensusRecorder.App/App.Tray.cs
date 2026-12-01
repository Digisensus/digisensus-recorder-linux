using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class RecorderApplication
{
    private TrayIcon? tray;
    private TrayHost? trayHost;
    private bool startedHidden;

    private bool RunsWithoutWindows =>
        BackgroundRunning.IsWanted(trayHost?.IsAvailable == true, startedHidden, services?.Recorder.LaunchAtLogin == true);

    private void ShowTray(IReadOnlyList<string> arguments)
    {
        if (services is null || window is null) return;
        startedHidden = LoginItem.WasUsed(arguments) || AppLaunch.Has(arguments, AppLaunch.Hidden);
        tray = new TrayIcon(this, services.Recorder, services.Messages, services.Updates, ShowForAnotherLaunch,
            () => OpenSettings(SettingsTab.General), () => OpenMessages(), Quit);
        trayHost = new TrayHost();
        trayHost.Changed += () => Dispatcher.UIThread.Post(DecideWhatClosingDoes);
        services.Recorder.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(RecorderModel.LaunchAtLogin)) DecideWhatClosingDoes();
        };
        window.Closing += KeepRecordingWhenClosed;
        window.KeyBindings.Add(new KeyBinding { Gesture = new KeyGesture(Key.Q, KeyModifiers.Control), Command = new Command(Quit) });
        DecideWhatClosingDoes();
        _ = trayHost.WatchAsync();
    }

    private void HideTray()
    {
        trayHost?.Dispose();
        tray?.Dispose();
    }

    private void DecideWhatClosingDoes()
    {
        if (window is not null) window.StaysInBackground = RunsWithoutWindows;
        if (onboardingWindow is not null) onboardingWindow.ShowsTray = trayHost?.IsAvailable == true;
    }

    private void KeepRecordingWhenClosed(object? sender, WindowClosingEventArgs closing)
    {
        if (window is null || services is null || window.IsQuitting || closing.Cancel) return;
        if (BackgroundRunning.WhenClosed(RunsWithoutWindows, services.Recorder.IsRecording) != ClosedWindow.Minimizes) return;
        closing.Cancel = true;
        window.WindowState = WindowState.Minimized;
    }
}
