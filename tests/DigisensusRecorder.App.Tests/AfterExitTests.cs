namespace DigisensusRecorder.App.Tests;

public class AfterExitTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public void TheProgramAskedForIsStartedOnceWithItsArguments()
    {
        var made = folder.File("made by the next program");
        AfterExit.Start("/bin/sh", "-c", "echo \"$0\" > \"$1\"", "--after-update", made);

        Assert.Null(AfterExit.Run());
        for (var attempt = 0; attempt < 100 && !(File.Exists(made) && File.ReadAllText(made).Length > 0); attempt += 1) Thread.Sleep(50);
        Assert.Equal("--after-update\n", File.ReadAllText(made));

        File.Delete(made);
        Assert.Null(AfterExit.Run());
        Thread.Sleep(200);
        Assert.False(File.Exists(made));
    }

    [Fact]
    public void AProgramThatCannotBeStartedIsReported()
    {
        AfterExit.Start(folder.File("gone.AppImage"), "--after-update");

        Assert.Contains("gone.AppImage", AfterExit.Run());
    }

    [Fact]
    public void NothingStartsWhenNothingWasAskedFor()
    {
        Assert.Null(AfterExit.Run());
    }
}
