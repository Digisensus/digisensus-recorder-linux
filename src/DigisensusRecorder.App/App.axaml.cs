using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using DigisensusRecorder.Capture;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class RecorderApplication : Application
{
    private readonly BannerPresenter banner = new();
    private readonly CancellationTokenSource running = new();
    private readonly JsonFileSettingsStore settings = new(AppPaths.Settings);
    private readonly LinuxMachine machine = new();
    private readonly AppLanguageSettings language;
    private readonly PowerEvents power = new();
    private const string WindowBeforeUpdateKey = "windowBeforeUpdate";
    private const string WindowWasActive = "active";
    private const string WindowWasShown = "shown";
    private static readonly TimeSpan SettleAfterWake = TimeSpan.FromSeconds(10);

    private IClassicDesktopStyleApplicationLifetime? desktop;
    private OnlyCopy? onlyCopy;
    private AppServices? services;
    private MainWindow? window;
    private MessagesWindow? messagesWindow;

    public RecorderApplication()
    {
        language = new AppLanguageSettings(settings, machine);
        L.UsePlatformStrings(LinuxStrings.In);
        L.Use(language);
        TextDirection.Use(language.InUse);
        var formats = AppLanguage.FormattingCulture(language.InUse, CultureInfo.CurrentCulture);
        CultureInfo.DefaultThreadCurrentCulture = formats;
        CultureInfo.CurrentCulture = formats;
    }

    public ISettingsStore Settings => settings;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Palette.Follow(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime) OnStartup(lifetime);
        base.OnFrameworkInitializationCompleted();
    }

    private void OnStartup(IClassicDesktopStyleApplicationLifetime lifetime)
    {
        desktop = lifetime;
        IReadOnlyList<string> arguments = lifetime.Args ?? [];
        onlyCopy = OnlyCopy.Claim(() => Dispatcher.UIThread.Post(ShowForAnotherLaunch));
        if (onlyCopy is null)
        {
            if (!StartsHidden(arguments)) OnlyCopy.AskTheRunningCopyToShow();
            Dispatcher.UIThread.Post(() => lifetime.Shutdown());
            return;
        }
        Dispatcher.UIThread.UnhandledException += Report;
        services = new AppServices(Dispatcher.UIThread, settings, machine, language);
        window = new MainWindow(services);
        KeepInstallationCurrent();
        banner.Host = window.BannerHost;
        ShowNotifications();
        window.Library.OpenSettings = OpenSettings;
        window.Closed += (_, _) => Quit();
        services.Recorder.PropertyChanged += RecorderChanged;
        services.Messages.Announced += announced => Dispatcher.UIThread.Post(() => Announce(announced));
        power.Resumed += PowerResumed;
        lifetime.Exit += (_, _) => OnExit();
        AnnounceUpdate();
        ShowTray(arguments);
        ShowFirstWindow(arguments);
        WatchFreeCalls();
        _ = services.StartAsync();
        _ = services.Messages.RunAsync(running.Token);
    }

    private void OnExit()
    {
        power.Resumed -= PowerResumed;
        power.Dispose();
        running.Cancel();
        window?.StopPlayer();
        HideTray();
        notifications?.Dispose();
        services?.Recorder.StopBeforeQuit();
        services?.Dispose();
        onlyCopy?.Dispose();
    }

    public void OpenMainWindow() => OpenMainWindow(activate: true);

    private void OpenMainWindow(bool activate)
    {
        if (window is null) return;
        window.ShowActivated = activate;
        window.Show();
        window.ShowActivated = true;
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        if (activate) window.Activate();
    }

    private void ShowForAnotherLaunch()
    {
        if (onboardingWindow is { } walkthrough) walkthrough.Activate();
        else OpenMainWindow();
    }

    private static bool StartsHidden(IReadOnlyList<string> arguments) =>
        LoginItem.WasUsed(arguments) || AppLaunch.Has(arguments, AppLaunch.Hidden) || AppLaunch.Has(arguments, AppLaunch.AfterUpdate);

    public void RememberWindowForUpdate()
    {
        if (window is { IsVisible: true } shown) Settings.Set(WindowBeforeUpdateKey, shown.IsActive ? WindowWasActive : WindowWasShown);
        else Settings.Remove(WindowBeforeUpdateKey);
    }

    private void RestoreWindowAfterUpdate()
    {
        var before = Settings.GetString(WindowBeforeUpdateKey);
        Settings.Remove(WindowBeforeUpdateKey);
        if (before is WindowWasActive or WindowWasShown) OpenMainWindow(activate: before == WindowWasActive);
    }

    public void OpenCall(long id)
    {
        window?.HideSettings();
        window?.Library.Focus(id);
        OpenMainWindow();
    }

    public void OpenSettings(SettingsTab tab)
    {
        window?.ShowSettings(tab);
        OpenMainWindow();
    }

    public void OpenMessages(long? id = null)
    {
        if (services is null) return;
        messagesWindow ??= new MessagesWindow(services.Messages, services.Shell);
        messagesWindow.Select(id);
        messagesWindow.Show();
        if (messagesWindow.WindowState == WindowState.Minimized) messagesWindow.WindowState = WindowState.Normal;
        messagesWindow.Activate();
    }

    public void QuitForUpdate() => Quit();

    private void Quit()
    {
        if (window is not null) window.IsQuitting = true;
        if (messagesWindow is not null) messagesWindow.IsQuitting = true;
        desktop?.Shutdown();
    }

    private void RecorderChanged(object? sender, PropertyChangedEventArgs change)
    {
        var recorder = services!.Recorder;
        if (change.PropertyName == nameof(RecorderModel.IsRecording)) PromptForFreeCalls();
        switch (change.PropertyName)
        {
            case nameof(RecorderModel.IsRecording) when recorder.IsRecording:
                banner.Show(new Banner(Glyph.Record, "Record", L.T("Recording started"), recorder.RecordingName ?? "", L.T("Stop"), () =>
                {
                    if (recorder.IsRecording) recorder.Toggle();
                })
                {
                    SecondButton = recorder.NeverRecordLabel,
                    SecondAction = () => recorder.NeverRecordCurrentCall(discarding: true),
                }, recorder.NeverRecordLabel is null ? 6 : 10);
                break;
            case nameof(RecorderModel.UnknownCall) when recorder.UnknownCall is { } call:
                AskAbout(call);
                break;
            case nameof(RecorderModel.LastSaved) when recorder.LastSaved is { } file:
                var offersFreeCalls = services.Library.TrialStatus is { IsOffer: true };
                banner.Show(new Banner(Glyph.Saved, "Good", L.T("Recording saved"), Path.GetFileName(file),
                    offersFreeCalls ? L.T("Transcribe Free") : L.T("View"), () => View(file, offersFreeCalls)), 8);
                PromptForFreeCalls(file);
                break;
            case nameof(RecorderModel.LastDiscarded) when recorder.LastDiscarded is { } discarded:
                banner.Show(new Banner(Glyph.HangUp, "Secondary", L.T("{0} not answered", discarded), L.T("Nobody spoke, so nothing was kept.")), 6);
                break;
        }
    }

    private void AskAbout(DetectedCall call) =>
        banner.Show(new Banner(Glyph.Microphone, "Record", L.T("{0} is using the microphone", call.Label),
            L.T("Record it now and every time? You can change this in Settings."), L.T("Record"), () => services!.Recorder.AlwaysRecord(call))
        {
            DetailLines = 3,
            SecondButton = L.T("Never record {0}", call.Label),
        }, 30);

    private void View(string file, bool offersFreeCalls)
    {
        var library = services!.Library;
        var recordings = library.Recordings;
        var name = Path.GetFileName(file);
        if ((recordings.FirstOrDefault(recording => recording.FileName == name) ?? recordings.FirstOrDefault())?.Id is not { } id)
        {
            OpenMainWindow();
            return;
        }
        OpenCall(id);
        if (offersFreeCalls && library.TrialStatus is { IsOffer: true }) library.TrialPrompt = new TrialPrompt(id);
    }

    private void Announce(IReadOnlyList<BroadcastMessage> announced)
    {
        if (announced.Count == 0) return;
        var message = announced[0];
        var summary = message.Summary.Length == 0 ? L.T("A message from Digisensus") : message.Summary;
        if (AnnouncedOnTheDesktop(message, summary)) return;
        banner.Show(new Banner(Glyph.Megaphone, "Accent", message.Title, summary, L.T("Open"), () => OpenMessages(message.Id)), 12);
    }

    private void PowerResumed() => _ = CatchUpAfterWake();

    private async Task CatchUpAfterWake()
    {
        try
        {
            await Task.Delay(SettleAfterWake, running.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        Dispatcher.UIThread.Post(() =>
        {
            if (services is not { } woken) return;
            _ = woken.Library.ResumeTranscriptions();
            _ = woken.Messages.PollAsync(running.Token);
        });
    }

    private void AnnounceUpdate()
    {
        var version = services!.App.Version;
        var previous = Settings.GetString("lastRunVersion");
        Settings.Set("lastRunVersion", version);
        if (previous is null || previous == version) return;
        banner.Show(new Banner(Glyph.Updated, "Accent", L.T("Updated to {0}", version), L.T("Digisensus Recorder is up to date.")), 6);
    }

    private void Report(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        services?.Log.Write($"unhandled: {e.Exception}");
        _ = MessageBox.ShowAsync(e.Exception.Message, AppPaths.AppName);
        e.Handled = true;
    }
}
