namespace DigisensusRecorder.App.Tests;

public class TrayIconTests
{
    [Fact]
    public void TheStateLineNamesTheRecording()
    {
        Assert.Equal("Recording · Zoom", TrayIcon.StateText(isRecording: true, autoRecord: true, "Zoom"));
        Assert.Equal("Recording", TrayIcon.StateText(isRecording: true, autoRecord: false, null));
    }

    [Fact]
    public void TheStateLineSaysWhenCallsAreRecordedByThemselves()
    {
        Assert.Equal("Auto-record on", TrayIcon.StateText(isRecording: false, autoRecord: true, null));
    }

    [Fact]
    public void AnIdleAppShowsItsName()
    {
        Assert.Equal("Digisensus Recorder", TrayIcon.StateText(isRecording: false, autoRecord: false, null));
    }
}
