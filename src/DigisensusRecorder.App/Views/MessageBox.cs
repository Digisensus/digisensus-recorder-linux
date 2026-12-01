using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public static class MessageBox
{
    public static Task ShowAsync(string message, string title) => AnswerAsync(message, title, null);

    public static Task<bool> AskAsync(string message, string title, string confirm) => AnswerAsync(message, title, confirm);

    private static async Task<bool> AnswerAsync(string message, string title, string? confirm)
    {
        var box = Box(message, title, confirm);
        if (FrontWindow.Current is { } owner) return await box.ShowDialog<bool>(owner);
        var closed = new TaskCompletionSource<bool>();
        var confirmed = false;
        box.Closing += (_, _) => confirmed = box.Tag is true;
        box.Closed += (_, _) => closed.TrySetResult(confirmed);
        box.Show();
        return await closed.Task;
    }

    private static Window Box(string message, string title, string? confirm)
    {
        var box = new Window
        {
            Title = title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            CanMinimize = false,
            CanMaximize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Palette.Brush("Canvas"),
            Foreground = Palette.Brush("Ink"),
            FontSize = 13,
            FlowDirection = TextDirection.Interface,
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 18, 0, 0) };
        var dismiss = Button(confirm is null ? L.T("Dismiss") : L.T("Cancel"), "SoftButton");
        dismiss.IsCancel = true;
        dismiss.IsDefault = true;
        dismiss.Click += (_, _) => Close(box, false);
        buttons.Children.Add(dismiss);
        if (confirm is not null)
        {
            var agree = Button(confirm, "AccentButton");
            agree.Height = double.NaN;
            agree.Padding = new Thickness(12, 5);
            agree.FontSize = 13;
            agree.Click += (_, _) => Close(box, true);
            buttons.Children.Add(agree);
        }
        var text = new StackPanel { Margin = new Thickness(22, 20, 22, 18) };
        text.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = message, Foreground = Palette.Brush("Secondary"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
        text.Children.Add(buttons);
        box.Content = text;
        box.Opened += (_, _) => dismiss.Focus();
        return box;
    }

    private static void Close(Window box, bool confirmed)
    {
        box.Tag = confirmed;
        box.Close(confirmed);
    }

    private static Button Button(string title, string theme) => new()
    {
        Content = title,
        Theme = Application.Current?.FindResource(theme) as ControlTheme,
    };
}
