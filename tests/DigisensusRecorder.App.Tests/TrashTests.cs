namespace DigisensusRecorder.App.Tests;

public class TrashTests
{
    [Fact]
    public void TheNoteRecordsWhereTheFileWasAndWhen()
    {
        var note = TrashNote.For("/home/ona/Music/Digisensus Recorder/rec 1 ž.ogg", new DateTime(2026, 12, 1, 9, 5, 7));

        Assert.Equal("[Trash Info]\nPath=/home/ona/Music/Digisensus%20Recorder/rec%201%20%C5%BE.ogg\nDeletionDate=2026-12-01T09:05:07\n", note);
    }

    [Fact]
    public void AFileMovesToTheTrashWithItsNote()
    {
        using var folder = new TemporaryFolder();
        var file = folder.File("call.ogg");
        var trash = folder.File("Trash");
        File.WriteAllText(file, "first");

        LinuxShell.MoveToTrash(file, trash);

        Assert.False(File.Exists(file));
        Assert.Equal("first", File.ReadAllText(Path.Combine(trash, "files", "call.ogg")));
        Assert.Contains($"Path={TrashNote.Escaped(Path.GetFullPath(file))}", File.ReadAllText(Path.Combine(trash, "info", "call.ogg.trashinfo")));
    }

    [Fact]
    public void ASecondFileOfTheSameNameKeepsBoth()
    {
        using var folder = new TemporaryFolder();
        var file = folder.File("call.ogg");
        var trash = folder.File("Trash");
        File.WriteAllText(file, "first");
        LinuxShell.MoveToTrash(file, trash);
        File.WriteAllText(file, "second");

        LinuxShell.MoveToTrash(file, trash);

        Assert.Equal("first", File.ReadAllText(Path.Combine(trash, "files", "call.ogg")));
        Assert.Equal("second", File.ReadAllText(Path.Combine(trash, "files", "call.2.ogg")));
        Assert.True(File.Exists(Path.Combine(trash, "info", "call.2.ogg.trashinfo")));
    }

    [Fact]
    public void AMissingFileIsLeftAlone()
    {
        using var folder = new TemporaryFolder();

        LinuxShell.MoveToTrash(folder.File("gone.ogg"), folder.File("Trash"));

        Assert.False(Directory.Exists(folder.File("Trash")));
    }
}
