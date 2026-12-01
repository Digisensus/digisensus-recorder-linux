namespace DigisensusRecorder.App.Tests;

public class OnlyCopyTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    [Fact]
    public void ASecondCopyIsTurnedAwayUntilTheFirstQuits()
    {
        using var folder = new TemporaryFolder();
        var runtime = folder.File("run");

        var first = OnlyCopy.Claim(runtime, () => { });
        Assert.NotNull(first);
        Assert.Null(OnlyCopy.Claim(runtime, () => { }));

        first.Dispose();
        using var next = OnlyCopy.Claim(runtime, () => { });
        Assert.NotNull(next);
    }

    [Fact]
    public void TheSecondCopyAsksTheFirstToShowItsWindow()
    {
        using var folder = new TemporaryFolder();
        var runtime = folder.File("run");
        using var shown = new SemaphoreSlim(0);
        using var first = OnlyCopy.Claim(runtime, () => shown.Release());

        OnlyCopy.AskTheRunningCopyToShow(runtime);
        OnlyCopy.AskTheRunningCopyToShow(runtime);

        Assert.True(shown.Wait(Patience));
        Assert.True(shown.Wait(Patience));
    }

    [Fact]
    public void AskingWhenNothingRunsDoesNothing()
    {
        using var folder = new TemporaryFolder();

        OnlyCopy.AskTheRunningCopyToShow(folder.File("run"));
    }

    [Fact]
    public void ARuntimePathTooLongForASocketIsLogged()
    {
        using var folder = new TemporaryFolder();
        var runtime = folder.File(new string('r', 120));
        var log = new RememberedLog();

        using var first = OnlyCopy.Claim(runtime, () => { }, log);

        Assert.NotNull(first);
        Assert.Null(OnlyCopy.Claim(runtime, () => { }, log));
        var line = Assert.Single(log.Lines);
        Assert.Contains("app.sock", line);
        Assert.Contains("second launch cannot bring this window forward", line);
    }

    [Fact]
    public void AUsualRuntimePathLogsNothing()
    {
        using var folder = new TemporaryFolder();
        var log = new RememberedLog();

        using var first = OnlyCopy.Claim(folder.File("run"), () => { }, log);

        Assert.Empty(log.Lines);
    }

    [Fact]
    public void TheRuntimeFolderIsPrivate()
    {
        using var folder = new TemporaryFolder();
        var runtime = folder.File("run");

        using var first = OnlyCopy.Claim(runtime, () => { });

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(runtime));
    }
}
