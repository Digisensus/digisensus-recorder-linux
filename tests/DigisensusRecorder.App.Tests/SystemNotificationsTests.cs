using DigisensusRecorder.Core;

namespace DigisensusRecorder.App.Tests;

public class SystemNotificationsTests
{
    private sealed class RememberedNotifier : INotifier
    {
        public List<(string Title, string Body, Action? Opened)> Shown { get; } = [];

        public void Notify(string title, string body, Action? opened = null) => Shown.Add((title, body, opened));
    }

    [Fact]
    public void UntilADesktopServiceAnswersTheAppShowsTheNotification()
    {
        var inApp = new RememberedNotifier();
        using var notifications = new SystemNotifications(inApp, () => { }, action => action(), new RememberedLog());
        Action opened = () => { };

        notifications.Notify("Title", "Body", opened);

        Assert.False(notifications.AreOn);
        Assert.Equal([("Title", "Body", opened)], inApp.Shown);
    }

    [Fact]
    public void MarkupCharactersInTheBodyAreShownAsText()
    {
        Assert.Equal("Tom &amp; Ona &lt;b&gt;", SystemNotifications.AsMarkup("Tom & Ona <b>"));
    }
}
