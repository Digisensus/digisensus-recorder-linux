using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed record Banner(string Glyph, string Tint, string Title, string Detail, string? Button = null, Action? Action = null)
{
    public int DetailLines { get; init; } = 1;

    public string? SecondButton { get; init; }

    public Action? SecondAction { get; init; }
}

public sealed class BannerPresenter : INotifier
{
    private const double NotificationSeconds = 8;
    private static readonly TimeSpan Fade = TimeSpan.FromSeconds(0.25);

    private readonly DispatcherTimer dismissTimer = new();
    private readonly DispatcherTimer hideTimer = new() { Interval = Fade };

    public BannerPresenter()
    {
        dismissTimer.Tick += (_, _) => Dismiss();
        hideTimer.Tick += (_, _) => Hide();
    }

    public ContentControl? Host { get; set; }

    public void Show(Banner banner, double seconds)
    {
        dismissTimer.Stop();
        hideTimer.Stop();
        if (Host is not { } host) return;
        host.Content = View(banner);
        host.IsVisible = true;
        host.Opacity = 1;
        dismissTimer.Interval = TimeSpan.FromSeconds(seconds);
        dismissTimer.Start();
    }

    public void Dismiss()
    {
        dismissTimer.Stop();
        if (Host is not { IsVisible: true } shown) return;
        shown.Opacity = 0;
        hideTimer.Start();
    }

    public void Notify(string title, string body, Action? opened = null) =>
        Dispatcher.UIThread.Post(() => Show(
            new Banner(Glyph.Megaphone, "Accent", title, body, opened is null ? null : L.T("Open"), opened) { DetailLines = 2 },
            NotificationSeconds));

    private void Hide()
    {
        hideTimer.Stop();
        if (Host is not { } host || dismissTimer.IsEnabled) return;
        host.IsVisible = false;
        host.Content = null;
    }

    private Control View(Banner banner)
    {
        var tint = Palette.Brush(banner.Tint);
        var row = new DockPanel { Width = 332 };

        var icon = new TextBlock
        {
            Text = banner.Glyph,
            FontSize = 22,
            Foreground = tint,
            Width = 28,
            Margin = new Thickness(0, 0, 12, 0),
        };
        icon.Classes.Add("Icon");
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);

        var close = new Button
        {
            Theme = Themed("IconButton"),
            Content = Glyph.Close,
            FontSize = 10,
            Width = 22,
            Height = 22,
            Margin = new Thickness(8, 0, 0, 0),
        };
        ToolTip.SetTip(close, L.T("Dismiss"));
        close.Click += (_, _) => Dismiss();
        DockPanel.SetDock(close, Dock.Right);
        row.Children.Add(close);

        if (banner.Button is { } title)
        {
            var action = new Button
            {
                Theme = Themed("StrongButton"),
                Background = tint,
                Foreground = Brushes.White,
                Content = title,
                Height = 28,
                Padding = new Thickness(12, 0, 12, 0),
                FontSize = 13,
                Margin = new Thickness(8, 0, 0, 0),
            };
            action.Click += (_, _) =>
            {
                banner.Action?.Invoke();
                Dismiss();
            };
            DockPanel.SetDock(action, Dock.Right);
            row.Children.Add(action);
        }

        var text = new StackPanel { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = banner.Title,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Brush("Ink"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = banner.DetailLines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MaxLines = 2,
        });
        text.Children.Add(new TextBlock
        {
            Text = banner.Detail,
            FontSize = 11,
            Foreground = Palette.Brush("Secondary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = banner.DetailLines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MaxLines = banner.DetailLines,
            Margin = new Thickness(0, 2, 0, 0),
        });
        if (banner.SecondButton is { } secondTitle)
        {
            var second = new Button
            {
                Theme = Themed("LinkButton"),
                Content = secondTitle,
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                Margin = new Thickness(0, 5, 0, 0),
            };
            second.Click += (_, _) =>
            {
                banner.SecondAction?.Invoke();
                Dismiss();
            };
            text.Children.Add(second);
        }
        row.Children.Add(text);

        return new Border
        {
            Background = Palette.Brush("Card"),
            BorderBrush = Palette.Brush("Border"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(18),
            Child = row,
            BoxShadow = new BoxShadows(new BoxShadow { Blur = 18, OffsetY = 3, Color = Color.FromArgb(0x33, 0, 0, 0) }),
            FlowDirection = TextDirection.Interface,
        };
    }

    private static ControlTheme? Themed(string key) => Application.Current?.FindResource(key) as ControlTheme;
}
