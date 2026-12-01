using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DigisensusRecorder.Audio;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class PlayerView : UserControl
{
    private PlayerModel? player;
    private TopLevel? window;
    private bool isAttached;
    private bool spaceIsDown;

    public PlayerView()
    {
        InitializeComponent();
        AutomationProperties.SetName(YouLane, L.T("{0}, playback position", L.T("You")));
        AutomationProperties.SetName(ThemLane, L.T("{0}, playback position", L.T("Them")));
        YouLane.SeekRequested += SeekTo;
        ThemLane.SeekRequested += SeekTo;
        DataContextChanged += (_, _) => Follow(isAttached ? DataContext as PlayerModel : null);
        Refresh();
    }

    public static string Clock(double time) => Core.Clock.Text(Math.Floor(time));

    public static string RateText(float rate) =>
        rate == MathF.Round(rate)
            ? string.Create(CultureInfo.InvariantCulture, $"{(int)rate}×")
            : rate.ToString("0.##", CultureInfo.CurrentCulture) + "×";

    public static string ChannelSuffix(ChannelMode mode) => mode switch
    {
        ChannelMode.Me => " · " + L.T("You"),
        ChannelMode.Them => " · " + L.T("Them"),
        _ => "",
    };

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        isAttached = true;
        Follow(DataContext as PlayerModel);
        WatchKeysOf(TopLevel.GetTopLevel(this));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        isAttached = false;
        Follow(null);
        WatchKeysOf(null);
    }

    private void Follow(PlayerModel? followed)
    {
        if (ReferenceEquals(player, followed)) return;
        if (player is not null) player.PropertyChanged -= PlayerChanged;
        player = followed;
        if (player is not null) player.PropertyChanged += PlayerChanged;
        Refresh();
    }

    private void WatchKeysOf(TopLevel? watched)
    {
        if (window is not null)
        {
            window.RemoveHandler(KeyDownEvent, KeyPressed);
            window.RemoveHandler(KeyUpEvent, KeyReleased);
        }
        window = watched;
        spaceIsDown = false;
        if (window is null) return;
        window.AddHandler(KeyDownEvent, KeyPressed, RoutingStrategies.Tunnel);
        window.AddHandler(KeyUpEvent, KeyReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void PlayerChanged(object? sender, PropertyChangedEventArgs change) => Refresh();

    private void Refresh()
    {
        var isPlaying = player?.IsPlaying ?? false;
        var duration = player?.Duration ?? 0;
        var currentTime = player?.CurrentTime ?? 0;
        var failure = player?.Failure;
        var peaks = player?.Peaks;

        PlayButton.IsEnabled = duration > 0;
        PlayGlyph.Text = isPlaying ? Glyph.Pause : Glyph.Play;
        ToolTip.SetTip(PlayButton, isPlaying ? L.T("Pause (Space)") : L.T("Play (Space)"));
        AutomationProperties.SetName(PlayButton, isPlaying ? L.T("Pause") : L.T("Play"));

        Lanes.Opacity = failure is null ? 1 : 0;
        Lanes.IsHitTestVisible = failure is null;
        FailureNotice.IsVisible = failure is not null;
        FailureText.Text = failure ?? "";
        Preparing.IsVisible = failure is null && (player?.IsPreparing ?? false);

        var progress = duration > 0 ? currentTime / duration : 0;
        var position = L.T("{0} of {1}", Clock(currentTime), Clock(duration));
        YouLane.Peaks = peaks is { Count: > 1 } ? peaks[1] : null;
        ThemLane.Peaks = peaks is { Count: > 0 } ? peaks[0] : null;
        YouLane.Progress = progress;
        ThemLane.Progress = progress;
        YouLane.PositionText = position;
        ThemLane.PositionText = position;

        CurrentTimeText.Text = Clock(currentTime);
        DurationText.Text = " / " + Clock(duration);
        SpeedButton.Content = RateText(player?.Rate ?? 1) + ChannelSuffix(player?.ChannelMode ?? ChannelMode.Both);
    }

    private void TogglePlayback(object? sender, RoutedEventArgs e) => player?.TogglePlayback();

    private void SeekTo(double fraction)
    {
        if (player is not { Duration: > 0 } playing) return;
        playing.Seek(playing.Duration * fraction);
    }

    private void ShowSpeedMenu(object? sender, RoutedEventArgs e)
    {
        if (player is not { } playing) return;
        var menu = new ContextMenu { Placement = PlacementMode.BottomEdgeAlignedRight };
        menu.Items.Add(Heading(L.T("Speed")));
        foreach (var rate in PlayerModel.Rates)
        {
            menu.Items.Add(Choice(RateText(rate), playing.Rate == rate, () => playing.Rate = rate));
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(Heading(L.T("Listen to")));
        menu.Items.Add(Choice(L.T("Both sides"), playing.ChannelMode == ChannelMode.Both, () => playing.ChannelMode = ChannelMode.Both));
        menu.Items.Add(Choice(L.T("Only them"), playing.ChannelMode == ChannelMode.Them, () => playing.ChannelMode = ChannelMode.Them));
        menu.Items.Add(Choice(L.T("Only you"), playing.ChannelMode == ChannelMode.Me, () => playing.ChannelMode = ChannelMode.Me));
        menu.Open(SpeedButton);
    }

    private static MenuItem Heading(string text) => new() { Header = text, IsEnabled = false };

    private static MenuItem Choice(string text, bool isChosen, Action choose)
    {
        var item = new MenuItem { Header = text, ToggleType = MenuItemToggleType.Radio, IsChecked = isChosen };
        item.Click += (_, _) => choose();
        return item;
    }

    private void KeyPressed(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space) return;
        var isRepeat = spaceIsDown;
        spaceIsDown = true;
        if (isRepeat || e.KeyModifiers != KeyModifiers.None) return;
        if (!IsEffectivelyVisible || player is not { Duration: > 0 } playing) return;
        if (KeepsSpace(window?.FocusManager?.GetFocusedElement())) return;
        playing.TogglePlayback();
        e.Handled = true;
    }

    private void KeyReleased(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space) spaceIsDown = false;
    }

    private bool KeepsSpace(IInputElement? focused) => focused switch
    {
        TextBox or MenuItem => true,
        ComboBox { IsEditable: true } => true,
        Button button => !ReferenceEquals(button, PlayButton),
        _ => false,
    };
}
