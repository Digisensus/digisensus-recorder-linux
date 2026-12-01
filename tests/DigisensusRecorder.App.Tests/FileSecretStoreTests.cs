namespace DigisensusRecorder.App.Tests;

public class FileSecretStoreTests
{
    [Fact]
    public void SecretsAreKeptBetweenStarts()
    {
        using var folder = new TemporaryFolder();
        var path = folder.File("secrets.json");
        var store = new FileSecretStore(path);

        store.Set("token", "abc");
        store.Set("key", "xyz");
        store.Delete("key");

        var reopened = new FileSecretStore(path);
        Assert.Equal("abc", reopened.Get("token"));
        Assert.Null(reopened.Get("key"));
    }

    [Fact]
    public void OnlyTheUserCanReadTheFile()
    {
        using var folder = new TemporaryFolder();
        var path = folder.File("secrets.json");
        var store = new FileSecretStore(path);

        store.Set("token", "abc");
        store.Set("token", "abcd");

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
    }

    [Fact]
    public void AnUnreadableFileStartsEmpty()
    {
        using var folder = new TemporaryFolder();
        var path = folder.File("secrets.json");
        File.WriteAllText(path, "not json");

        Assert.Null(new FileSecretStore(path).Get("token"));
    }
}
