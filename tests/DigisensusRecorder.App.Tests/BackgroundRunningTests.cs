namespace DigisensusRecorder.App.Tests;

public class BackgroundRunningTests
{
    [Fact]
    public void WithATrayTheClosedWindowHides()
    {
        var runs = BackgroundRunning.IsWanted(hasTray: true, startedHidden: false, opensAtLogin: false);

        Assert.Equal(ClosedWindow.Hides, BackgroundRunning.WhenClosed(runs, isRecording: false));
    }

    [Fact]
    public void WithoutATrayTheClosedWindowQuitsTheApp()
    {
        var runs = BackgroundRunning.IsWanted(hasTray: false, startedHidden: false, opensAtLogin: false);

        Assert.Equal(ClosedWindow.QuitsTheApp, BackgroundRunning.WhenClosed(runs, isRecording: false));
    }

    [Fact]
    public void WithoutATrayARecordingKeepsTheWindowMinimized()
    {
        var runs = BackgroundRunning.IsWanted(hasTray: false, startedHidden: false, opensAtLogin: false);

        Assert.Equal(ClosedWindow.Minimizes, BackgroundRunning.WhenClosed(runs, isRecording: true));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AnAppMeantToBeAlwaysReadyStaysWithoutATray(bool startedHidden, bool opensAtLogin)
    {
        var runs = BackgroundRunning.IsWanted(hasTray: false, startedHidden, opensAtLogin);

        Assert.Equal(ClosedWindow.Hides, BackgroundRunning.WhenClosed(runs, isRecording: false));
        Assert.Equal(ClosedWindow.Hides, BackgroundRunning.WhenClosed(runs, isRecording: true));
    }
}
