namespace DigisensusRecorder.Capture.Tests;

public class CallDetectorTests
{
    [Theory]
    [InlineData("Meet - abc-defg-hij - Chromium", "Meet")]
    [InlineData("Meet - abc-defg-hij \u2014 Mozilla Firefox", "Meet")]
    [InlineData("Zoom - Google Chrome", "Zoom")]
    [InlineData("Weekly sync | Microsoft Teams - Brave", "Teams")]
    public void ABrowserWindowTitleNamesTheMeeting(string title, string label)
    {
        Assert.Equal(label, CallDetector.LabelForWindowTitles(["New Tab - Chromium", title]));
    }

    [Fact]
    public void TitlesWithoutAMeetingGiveNoLabel()
    {
        Assert.Null(CallDetector.LabelForWindowTitles(["Inbox - Chromium", "Playback", "RecordStream"]));
        Assert.Null(CallDetector.LabelForWindowTitles([]));
    }
}
