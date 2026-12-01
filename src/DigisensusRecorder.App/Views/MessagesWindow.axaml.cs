using System.Globalization;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed record MessageRow(BroadcastMessage Message, bool IsRead)
{
    public string Title => Message.Title;

    public string Summary => Message.Summary;

    public string Date => LocalCalendar.Current.WallClock(Message.PublishedAt).ToString("d MMM yyyy", CultureInfo.CurrentCulture);

    public double UnreadOpacity => IsRead ? 0 : 1;

    public FontWeight Weight => IsRead ? FontWeight.Normal : FontWeight.SemiBold;
}

public partial class MessagesWindow : Window
{
    private readonly MessageCenter center;
    private readonly ILinkOpener links;
    private string? shown;
    private bool refreshing;

    public MessagesWindow(MessageCenter center, ILinkOpener links)
    {
        this.center = center;
        this.links = links;
        InitializeComponent();
        TextDirection.Apply(this);
        center.Changed += () => Dispatcher.UIThread.Post(Refresh);
        Refresh();
    }

    public bool IsQuitting { get; set; }

    public void Select(long? id)
    {
        if (id is not null) center.Selected = id;
        else if (center.Selected is null) center.Selected = center.Messages.FirstOrDefault()?.Id;
        Refresh();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!IsQuitting)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }

    private void Refresh()
    {
        refreshing = true;
        var read = center.Read;
        var rows = center.Messages.Select(message => new MessageRow(message, read.Contains(message.Id))).ToList();
        List.ItemsSource = rows;
        List.SelectedItem = rows.FirstOrDefault(row => row.Message.Id == center.Selected);
        refreshing = false;
        NoMessages.IsVisible = rows.Count == 0;

        var message = rows.FirstOrDefault(row => row.Message.Id == center.Selected)?.Message;
        Hint.Text = rows.Count == 0 ? L.T("Messages from Digisensus show up here.") : L.T("Select a message.");
        Hint.IsVisible = message is null;
        Reader.IsVisible = message is not null;
        if (message is null)
        {
            shown = null;
            Reader.Content = null;
            return;
        }
        var key = string.Create(CultureInfo.InvariantCulture, $"{message.Id}-{message.UpdatedAt.ToUnixTimeMilliseconds()}");
        if (key == shown) return;
        shown = key;
        Reader.Content = MessageDocument.Of(message, links.Open);
        Reader.Offset = default;
        center.MarkRead(message.Id);
    }

    private void Choose(object? sender, SelectionChangedEventArgs e)
    {
        if (refreshing || List.SelectedItem is not MessageRow row) return;
        center.Selected = row.Message.Id;
        center.MarkRead(row.Message.Id);
        Refresh();
    }
}
