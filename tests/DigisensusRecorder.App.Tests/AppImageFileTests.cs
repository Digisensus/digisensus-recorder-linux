using DigisensusRecorder.Core;

namespace DigisensusRecorder.App.Tests;

public class AppImageFileTests : IDisposable
{
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private readonly TemporaryFolder folder = new();

    public void Dispose()
    {
        File.SetUnixFileMode(folder.Path, OwnerOnly);
        folder.Dispose();
    }

    private AppImageFile Installed(string contents = "build 1")
    {
        var path = folder.File("Digisensus Recorder.AppImage");
        File.WriteAllText(path, contents);
        File.SetUnixFileMode(path, OwnerOnly | UnixFileMode.GroupRead);
        return new AppImageFile(path);
    }

    private string Downloaded(string contents = "build 2")
    {
        var updates = Directory.CreateDirectory(folder.File("Updates")).FullName;
        var path = Path.Combine(updates, "Digisensus-Recorder-1.6.1-2.AppImage");
        File.WriteAllText(path, contents);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return path;
    }

    [Fact]
    public void TheNewVersionTakesTheOldOnesPlaceAndStaysRunnable()
    {
        var image = Installed();
        image.ReplaceWith(Downloaded(), _ => true);

        Assert.Equal("build 2", File.ReadAllText(image.Path));
        Assert.Equal(OwnerOnly | UnixFileMode.GroupRead, File.GetUnixFileMode(image.Path));
        Assert.Equal(["Digisensus Recorder.AppImage"], Directory.GetFiles(folder.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void AnImageThatLostItsRunPermissionGetsItBack()
    {
        var image = Installed();
        File.SetUnixFileMode(image.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        image.ReplaceWith(Downloaded(), _ => true);

        Assert.True(File.GetUnixFileMode(image.Path).HasFlag(UnixFileMode.UserExecute));
    }

    [Fact]
    public void ACopyThatFailsItsChecksNeverReplacesTheApp()
    {
        var image = Installed();
        string? checkedFile = null;
        Assert.Throws<UpdateRefused>(() => image.ReplaceWith(Downloaded(), copy =>
        {
            checkedFile = copy;
            return false;
        }));

        Assert.Equal(image.Incoming, checkedFile);
        Assert.Equal("build 1", File.ReadAllText(image.Path));
        Assert.False(File.Exists(image.Incoming));
    }

    [Fact]
    public void TheCopyIsCheckedNextToTheAppBeforeItIsSwappedIn()
    {
        var image = Installed();
        image.ReplaceWith(Downloaded(), copy =>
        {
            Assert.Equal(Path.GetDirectoryName(image.Path), Path.GetDirectoryName(copy));
            Assert.Equal("build 2", File.ReadAllText(copy));
            Assert.Equal("build 1", File.ReadAllText(image.Path));
            return true;
        });
    }

    [Fact]
    public void AMissingDownloadLeavesTheAppAlone()
    {
        var image = Installed();
        Assert.ThrowsAny<IOException>(() => image.ReplaceWith(folder.File("nothing.AppImage"), _ => true));
        Assert.Equal("build 1", File.ReadAllText(image.Path));
    }

    [Fact]
    public void AnInterruptedCopyIsClearedAway()
    {
        var image = Installed();
        File.WriteAllText(image.Incoming, "half");
        image.RemoveLeftovers();

        Assert.False(File.Exists(image.Incoming));
        Assert.True(File.Exists(image.Path));
    }

    [Fact]
    public void AnImageInAFolderTheUserCanWriteToCanBeReplaced()
    {
        Assert.True(Installed().CanBeReplaced);
    }

    [Fact]
    public void AnImageInAReadOnlyFolderCannotBeReplaced()
    {
        if (Environment.UserName == "root") return;
        var image = Installed();
        File.SetUnixFileMode(folder.Path, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        Assert.False(image.CanBeReplaced);
    }

    [Fact]
    public void AReadOnlyImageCannotBeReplaced()
    {
        if (Environment.UserName == "root") return;
        var image = Installed();
        File.SetUnixFileMode(image.Path, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        Assert.False(image.CanBeReplaced);
    }

    [Theory]
    [InlineData(0x3E, "x64")]
    [InlineData(0xB7, "arm64")]
    [InlineData(0x28, null)]
    public void TheProgramHeaderSaysWhichProcessorAnImageIsFor(byte machine, string? expected)
    {
        var path = folder.File("program");
        File.WriteAllBytes(path, [0x7F, (byte)'E', (byte)'L', (byte)'F', 2, 1, 1, 0, (byte)'A', (byte)'I', 2, 0, 0, 0, 0, 0, 3, 0, machine, 0, 1, 0, 0, 0]);

        Assert.Equal(expected, AppImageFile.ProcessorOf(path));
    }

    [Theory]
    [InlineData("MZ this is an installer for another system")]
    [InlineData("\u007fELF")]
    [InlineData("")]
    public void AFileThatIsNotALinuxProgramIsForNoProcessor(string contents)
    {
        var path = folder.File("program");
        File.WriteAllText(path, contents);

        Assert.Null(AppImageFile.ProcessorOf(path));
    }

    [Fact]
    public void AnImageThatIsGoneCannotBeReplaced()
    {
        Assert.False(new AppImageFile(folder.File("gone.AppImage")).CanBeReplaced);
    }
}
