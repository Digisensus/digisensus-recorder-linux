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

    [Fact]
    public void AProgramThatIsNotKnownIsNamedByItsStream()
    {
        Assert.Equal(new Core.CallIdentity("talkapp", "Talk", "TalkApp", null), CallDetector.UnknownApp("TalkApp", "Talk"));
        Assert.Equal("obs", CallDetector.UnknownApp("obs", "")?.Name);
        Assert.Null(CallDetector.UnknownApp("wireplumber", "WirePlumber"));
        Assert.Null(CallDetector.UnknownApp("", "Talk"));
    }

    [Fact]
    public void StreamsWithoutAPageTitleSayNothingAboutTheWebsite()
    {
        Assert.Equal(["ChatGPT"], CallDetector.PageTitlesAmong(["Playback", "RecordStream", "ChatGPT", ""]));
    }
}
