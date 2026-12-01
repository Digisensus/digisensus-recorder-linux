namespace DigisensusRecorder.App.Tests;

public class LoginItemTests
{
    [Fact]
    public void TheEntryStartsTheAppWithTheLoginArgument()
    {
        var entry = LoginItem.Entry("/opt/Digisensus Recorder/digisensus-recorder");

        Assert.StartsWith("[Desktop Entry]\n", entry);
        Assert.Contains("\nType=Application\n", entry);
        Assert.Contains("\nName=Digisensus Recorder\n", entry);
        Assert.Contains("\nExec=\"/opt/Digisensus Recorder/digisensus-recorder\" --launched-at-login\n", entry);
    }

    [Fact]
    public void SpecialCharactersInThePathAreEscaped()
    {
        Assert.Equal("\"/a/50%% \\$off/\\\"x\\\"/\\`y\\`/b\\\\c\"", LoginItem.Quoted("/a/50% $off/\"x\"/`y`/b\\c"));
    }

    [Fact]
    public void TheArgumentMarksALoginStart()
    {
        Assert.True(LoginItem.WasUsed(["--launched-at-login"]));
        Assert.False(LoginItem.WasUsed(["--hidden"]));
    }
}
