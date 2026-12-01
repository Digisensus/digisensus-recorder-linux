using System.ComponentModel;
using Avalonia.Threading;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class RecorderApplication
{
    private const double ProblemSeconds = 10;

    private SystemNotifications? notifications;

    private void ShowNotifications()
    {
        if (services is null) return;
        notifications = new SystemNotifications(banner, OpenMainWindow, action => Dispatcher.UIThread.Post(action), services.Log);
        services.Recorder.Notifier = notifications;
        services.Recorder.PropertyChanged += SayWhyNothingIsRecorded;
        _ = notifications.WatchAsync();
    }

    private bool AnnouncedOnTheDesktop(BroadcastMessage message, string summary)
    {
        if (notifications is not { AreOn: true } desktop) return false;
        desktop.Notify(message.Title, summary, () => OpenMessages(message.Id));
        return true;
    }

    private void SayWhyNothingIsRecorded(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName is not (nameof(RecorderModel.Message) or nameof(RecorderModel.IsBusy))) return;
        if (services?.Recorder is not { IsRecording: false, IsBusy: false, Message: { } problem }) return;
        banner.Show(new Banner(Glyph.Warning, "Record", AppPaths.AppName, problem) { DetailLines = 2 }, ProblemSeconds);
    }
}
