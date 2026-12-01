using DigisensusRecorder.Core;

namespace DigisensusRecorder.App.Tests;

public class DesktopIntegrationTests : IDisposable
{
    private static readonly string[] Packaged =
    [
        "[Desktop Entry]",
        "Type=Application",
        "Name=Digisensus Recorder",
        "Exec=digisensus-recorder",
        "Icon=com.digisensus.recorder",
        "X-AppImage-Version=1.6.0",
    ];

    private readonly TemporaryFolder home = new();
    private readonly string mount;
    private readonly string image;
    private readonly DesktopFolders folders;

    public DesktopIntegrationTests()
    {
        mount = Directory.CreateDirectory(home.File("mount")).FullName;
        File.WriteAllLines(Path.Combine(mount, "com.digisensus.recorder.desktop"), Packaged);
        File.WriteAllText(Path.Combine(mount, "com.digisensus.recorder.png"), "icon 1");
        image = PutImage("Applications", "Digisensus Recorder.AppImage");
        folders = new DesktopFolders(
            home.File("share/applications"), home.File("share/icons/hicolor/256x256/apps"), home.File("local/bin"),
            home.File("share/digisensus-recorder/bin"), home.File("config/autostart/com.digisensus.recorder.desktop"));
    }

    public void Dispose() => home.Dispose();

    private string PutImage(string folder, string name)
    {
        var path = Path.Combine(Directory.CreateDirectory(home.File(folder)).FullName, name);
        File.WriteAllText(path, "image");
        return path;
    }

    private DesktopIntegration Integration(string? at = null) => new(new AppImageRun(at ?? image, mount), folders);

    private static void Put(string path, string contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
    }

    [Fact]
    public void TheLauncherStartsTheImageWhereItReallyIs()
    {
        var integration = Integration();
        Assert.Empty(integration.Refresh());

        var launcher = File.ReadAllText(integration.Launcher);
        Assert.Equal(Path.Combine(folders.Applications, "com.digisensus.recorder.desktop"), integration.Launcher);
        Assert.StartsWith("[Desktop Entry]\nType=Application\nName=Digisensus Recorder\n", launcher);
        Assert.Contains($"\nExec=\"{image}\"\n", launcher);
        Assert.Contains($"\nTryExec={image}\n", launcher);
        Assert.Contains("\nIcon=com.digisensus.recorder\n", launcher);
        Assert.Contains("\nX-AppImage-Version=1.6.0\n", launcher);
        Assert.Contains($"\n{DesktopIntegration.OursMark}\n", launcher);
    }

    [Fact]
    public void TheLauncherFollowsTheImageWhenItMoves()
    {
        Integration().Refresh();
        var moved = PutImage("Elsewhere", "Recorder.AppImage");
        var integration = Integration(moved);
        integration.Refresh();

        var launcher = File.ReadAllText(integration.Launcher);
        Assert.Contains($"\nExec=\"{moved}\"\n", launcher);
        Assert.DoesNotContain(image, launcher);
        Assert.Single(launcher.Split('\n'), line => line == DesktopIntegration.OursMark);
    }

    [Fact]
    public void ALauncherSomeoneElseWroteIsLeftAlone()
    {
        var integration = Integration();
        Put(integration.Launcher, "[Desktop Entry]\nExec=/opt/mine/digisensus-recorder\n");
        integration.Refresh();

        Assert.Equal("[Desktop Entry]\nExec=/opt/mine/digisensus-recorder\n", File.ReadAllText(integration.Launcher));
    }

    [Fact]
    public void NoSecondLauncherWhenAnotherToolAlreadyStartsTheImage()
    {
        var integration = Integration();
        integration.Refresh();
        Assert.True(File.Exists(integration.Launcher));
        var theirs = Path.Combine(folders.Applications, "digisensus_recorder.desktop");
        Put(theirs, $"[Desktop Entry]\nName=Digisensus Recorder\nExec=\"{image}\" %U\n");
        integration.Refresh();

        Assert.False(File.Exists(integration.Launcher));
        Assert.True(File.Exists(theirs));
    }

    [Fact]
    public void ArgumentsOfThePackagedLauncherAreKept()
    {
        var text = DesktopIntegration.LauncherText(["[Desktop Entry]", "Exec=digisensus-recorder %U", "TryExec=digisensus-recorder"],
            "/home/me/My Apps/50% $off.AppImage");

        Assert.Equal(
            "[Desktop Entry]\nExec=\"/home/me/My Apps/50%% \\$off.AppImage\" %U\nTryExec=/home/me/My Apps/50% $off.AppImage\n"
            + DesktopIntegration.OursMark + "\n", text);
    }

    [Fact]
    public void TheIconIsCopiedAndReplacedWhenItChanges()
    {
        var integration = Integration();
        integration.Refresh();
        Assert.Equal("icon 1", File.ReadAllText(integration.Icon));

        File.WriteAllText(Path.Combine(mount, "com.digisensus.recorder.png"), "icon 2");
        integration.Refresh();
        Assert.Equal("icon 2", File.ReadAllText(integration.Icon));
    }

    [Fact]
    public void TheCommandRunsTheHelperInsideTheImage()
    {
        var integration = Integration();
        integration.Refresh();

        Assert.Equal($"#!/bin/sh\nexec '{image}' recorder \"$@\"\n", File.ReadAllText(integration.OwnCommand));
        Assert.True(File.GetUnixFileMode(integration.OwnCommand).HasFlag(UnixFileMode.UserExecute));
        Assert.Equal(integration.OwnCommand, new FileInfo(integration.SharedCommand).LinkTarget);
        Assert.Equal(Path.Combine(folders.Commands, "recorder"), integration.Command);
    }

    [Fact]
    public void TheCommandKeepsItsPlaceWhenTheImageMoves()
    {
        var before = Integration();
        before.Refresh();
        var moved = PutImage("Elsewhere", "Recorder.AppImage");
        var after = Integration(moved);
        after.Refresh();

        Assert.Equal(before.Command, after.Command);
        Assert.Contains($"exec '{moved}' recorder", File.ReadAllText(after.Command));
    }

    [Fact]
    public void AQuoteInThePathCannotEndTheCommand()
    {
        Assert.Equal("#!/bin/sh\nexec '/home/o'\\''neil/R.AppImage' recorder \"$@\"\n", DesktopIntegration.CommandText("/home/o'neil/R.AppImage"));
    }

    [Fact]
    public void AnotherProgramCalledRecorderIsLeftAlone()
    {
        var integration = Integration();
        Put(integration.SharedCommand, "#!/bin/sh\necho mine\n");
        Assert.Empty(integration.Refresh());

        Assert.Equal("#!/bin/sh\necho mine\n", File.ReadAllText(integration.SharedCommand));
        Assert.Equal(integration.OwnCommand, integration.Command);
        Assert.True(File.Exists(integration.OwnCommand));
    }

    [Fact]
    public void ALinkToAnotherRecorderIsLeftAlone()
    {
        var integration = Integration();
        var theirs = home.File("opt/recorder");
        Put(theirs, "theirs");
        Directory.CreateDirectory(folders.Commands);
        File.CreateSymbolicLink(integration.SharedCommand, theirs);
        integration.Refresh();

        Assert.Equal(theirs, new FileInfo(integration.SharedCommand).LinkTarget);
        Assert.Equal(integration.OwnCommand, integration.Command);
    }

    [Fact]
    public void ALoginItemFollowsTheImageWhenItMoves()
    {
        Put(folders.Autostart, LoginItem.Entry("/old/place/Recorder.AppImage"));
        Integration().Refresh();

        Assert.Equal(LoginItem.Entry(image), File.ReadAllText(folders.Autostart));
    }

    [Fact]
    public void NoLoginItemIsMadeWhenThereIsNone()
    {
        Integration().Refresh();
        Assert.False(File.Exists(folders.Autostart));
    }

    [Fact]
    public void ALoginItemThatWasSwitchedOffStaysAsItIs()
    {
        var off = LoginItem.Entry("/old/place/Recorder.AppImage").Replace("X-GNOME-Autostart-enabled=true", "X-GNOME-Autostart-enabled=false");
        Put(folders.Autostart, off);
        Integration().Refresh();

        Assert.Equal(off, File.ReadAllText(folders.Autostart));
    }

    [Fact]
    public void AnAutostartEntryThatIsNotOursStaysAsItIs()
    {
        Put(folders.Autostart, "[Desktop Entry]\nType=Application\nExec=/opt/mine/digisensus-recorder --minimized\n");
        Integration().Refresh();

        Assert.Equal("[Desktop Entry]\nType=Application\nExec=/opt/mine/digisensus-recorder --minimized\n", File.ReadAllText(folders.Autostart));
    }

    [Fact]
    public void ASecondRefreshChangesNothing()
    {
        var integration = Integration();
        integration.Refresh();
        var written = new[] { integration.Launcher, integration.Icon, integration.OwnCommand }
            .ToDictionary(path => path, File.GetLastWriteTimeUtc);
        integration.Refresh();

        Assert.All(written, file => Assert.Equal(file.Value, File.GetLastWriteTimeUtc(file.Key)));
    }

    [Fact]
    public void APathThatCannotBeWrittenIntoALauncherIsRefused()
    {
        var integration = Integration(home.File("Applications/two\nlines.AppImage"));

        Assert.Single(integration.Refresh());
        Assert.False(File.Exists(integration.Launcher));
    }
}
