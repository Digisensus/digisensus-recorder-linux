using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DigisensusRecorder.Core;
using Shell = Avalonia.Controls;

namespace DigisensusRecorder.App;

public sealed class TrayIcon : IDisposable
{
    private const int IconSize = 64;
    private const double DotShare = 0.44;
    private static readonly Color RecordingDot = Color.FromRgb(0xD6, 0x34, 0x2C);
    private static readonly Color ArmedDot = Color.FromRgb(0x2F, 0x6B, 0xD8);

    private readonly RecorderModel recorder;
    private readonly MessageCenter messages;
    private readonly IUpdateController updates;
    private readonly Application application;
    private readonly Shell.TrayIcon icon;
    private readonly NativeMenuItem state = new() { IsEnabled = false };
    private readonly NativeMenuItem record = new();
    private readonly NativeMenuItem neverRecord = new();
    private readonly NativeMenuItem inbox = new();
    private readonly NativeMenuItem update = new();
    private readonly Action showMenuLater;
    private Color? dotShown;
    private bool hasIcon;

    public TrayIcon(Application application, RecorderModel recorder, MessageCenter messages, IUpdateController updates, Action openApp,
        Action openSettings, Action openMessages, Action quit)
    {
        this.application = application;
        this.recorder = recorder;
        this.messages = messages;
        this.updates = updates;

        record.Click += (_, _) => recorder.Toggle();
        neverRecord.Click += (_, _) => recorder.NeverRecordCurrentCall(discarding: false);
        inbox.Click += (_, _) => openMessages();
        update.Click += (_, _) => updates.InstallNow();
        var menu = new NativeMenu();
        menu.Opening += (_, _) => ShowMenu();
        menu.Items.Add(state);
        menu.Items.Add(record);
        menu.Items.Add(neverRecord);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(Item(L.T("Open Digisensus Recorder"), openApp));
        menu.Items.Add(inbox);
        menu.Items.Add(Item(L.T("Settings…"), openSettings));
        menu.Items.Add(update);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(Item(L.T("Quit Digisensus Recorder"), quit));

        icon = new Shell.TrayIcon { Menu = menu, ToolTipText = AppPaths.AppName };
        icon.Clicked += (_, _) => openApp();
        showMenuLater = () => Dispatcher.UIThread.Post(ShowMenu);
        recorder.PropertyChanged += RecorderChanged;
        messages.Changed += showMenuLater;
        updates.PropertyChanged += UpdatesChanged;
        ShowState();
        Shell.TrayIcon.SetIcons(application, [icon]);
    }

    public static string StateText(bool isRecording, bool autoRecord, string? recordingName) =>
        isRecording ? recordingName is { Length: > 0 } name ? L.T("Recording · {0}", name) : L.T("Recording")
        : autoRecord ? L.T("Auto-record on")
        : AppPaths.AppName;

    public void Dispose()
    {
        recorder.PropertyChanged -= RecorderChanged;
        messages.Changed -= showMenuLater;
        updates.PropertyChanged -= UpdatesChanged;
        Shell.TrayIcon.SetIcons(application, null);
        icon.Dispose();
    }

    private static NativeMenuItem Item(string title, Action chosen)
    {
        var item = new NativeMenuItem(title);
        item.Click += (_, _) => chosen();
        return item;
    }

    private void UpdatesChanged(object? sender, PropertyChangedEventArgs change) => showMenuLater();

    private void RecorderChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName is nameof(RecorderModel.IsRecording) or nameof(RecorderModel.AutoRecord) or nameof(RecorderModel.RecordingName)
            or nameof(RecorderModel.IsBusy) or nameof(RecorderModel.NeverRecordLabel))
        {
            ShowState();
        }
    }

    private void ShowState()
    {
        Color? dot = recorder.IsRecording ? RecordingDot : recorder.AutoRecord ? ArmedDot : null;
        if (!hasIcon || dot != dotShown)
        {
            icon.Icon = new WindowIcon(Drawn(dot));
            dotShown = dot;
            hasIcon = true;
        }
        ShowMenu();
    }

    private void ShowMenu()
    {
        state.Header = StateText(recorder.IsRecording, recorder.AutoRecord, recorder.RecordingName);
        record.Header = recorder.IsRecording ? L.T("Stop") : L.T("Record");
        record.IsEnabled = !recorder.IsBusy;
        neverRecord.Header = recorder.NeverRecordLabel;
        neverRecord.IsVisible = recorder.NeverRecordLabel is not null;
        var unread = messages.UnreadCount;
        inbox.Header = unread > 0 ? L.T("Messages ({0} new)", unread) : L.T("Messages");
        inbox.IsVisible = messages.Messages.Count > 0;
        update.IsVisible = updates.IsEnabled;
        update.Header = updates.Pending?.IsReady == true ? L.T("Restart to Update") : L.T("Check for Updates…");
        update.IsEnabled = !updates.RestartWaitsForRecording;
        update.ToolTip = updates.RestartWaitsForRecording ? L.T("Updates wait until the recording ends") : null;
    }

    private static Bitmap Drawn(Color? dot)
    {
        var picture = new RenderTargetBitmap(new PixelSize(IconSize, IconSize));
        using var context = picture.CreateDrawingContext();
        context.DrawImage(AppIcon.Large, new Rect(0, 0, IconSize, IconSize));
        if (dot is not { } color) return picture;
        var full = IconSize * DotShare;
        var corner = IconSize - full;
        context.DrawEllipse(Brushes.White, null, new Rect(corner - 2, corner - 2, full + 2, full + 2));
        context.DrawEllipse(new SolidColorBrush(color), null, new Rect(corner, corner, full, full));
        return picture;
    }
}
