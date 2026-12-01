namespace DigisensusRecorder.App.Tests;

public sealed class DesktopSecretStoreTests : IDisposable
{
    private sealed class FakeKeyring : IKeyring
    {
        public Dictionary<string, string> Kept { get; } = [];

        public KeyringState State { get; set; } = KeyringState.Open;

        public bool Refuses { get; set; }

        public bool Forgets { get; set; }

        public int Asked { get; private set; }

        public string? Get(string key)
        {
            Answer();
            return Kept.GetValueOrDefault(key);
        }

        public void Set(string key, string value)
        {
            Answer();
            if (!Forgets) Kept[key] = value;
        }

        public void Delete(string key)
        {
            Answer();
            Kept.Remove(key);
        }

        private void Answer()
        {
            Asked++;
            if (State != KeyringState.Open || Refuses) throw new KeyringException("no answer");
        }
    }

    private readonly TemporaryFolder folder = new();
    private readonly FakeKeyring keyring = new();
    private readonly RememberedLog log = new();

    private string FilePath => folder.File("secrets.json");

    private DesktopSecretStore Store() => new(keyring, new FileSecretStore(FilePath), log);

    private FileSecretStore File() => new(FilePath);

    public void Dispose() => folder.Dispose();

    [Fact]
    public void SecretsGoToTheKeyringAndNotToTheFile()
    {
        var store = Store();

        store.Set("token", "abc");

        Assert.Equal("abc", keyring.Kept["token"]);
        Assert.False(System.IO.File.Exists(FilePath));
        Assert.Equal("abc", store.Get("token"));
        Assert.Equal("abc", Store().Get("token"));
    }

    [Theory]
    [InlineData(KeyringState.Absent)]
    [InlineData(KeyringState.Closed)]
    public void WithoutAKeyringTheFileIsUsed(KeyringState state)
    {
        keyring.State = state;
        var store = Store();

        store.Set("token", "abc");

        Assert.Empty(keyring.Kept);
        Assert.Equal("abc", File().Get("token"));
        Assert.Equal("abc", store.Get("token"));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, System.IO.File.GetUnixFileMode(FilePath));
    }

    [Fact]
    public void FileSecretsMoveIntoTheKeyringOnce()
    {
        File().Set("token", "abc");
        File().Set("key", "xyz");
        var store = Store();

        Assert.Equal("abc", store.Get("token"));

        Assert.Equal("abc", keyring.Kept["token"]);
        Assert.Equal("xyz", keyring.Kept["key"]);
        Assert.False(System.IO.File.Exists(FilePath));
        Assert.Contains(log.Lines, line => line.Contains("moved 2"));
        var asked = keyring.Asked;
        Assert.Equal("xyz", store.Get("key"));
        Assert.Equal(asked, keyring.Asked);
    }

    [Fact]
    public void ASecretTheKeyringRefusesStaysInTheFile()
    {
        File().Set("token", "abc");
        keyring.Refuses = true;
        var store = Store();

        Assert.Equal("abc", store.Get("token"));

        Assert.Equal("abc", File().Get("token"));
        Assert.Empty(keyring.Kept);
    }

    [Fact]
    public void ASecretTheKeyringDoesNotGiveBackStaysInTheFile()
    {
        File().Set("token", "abc");
        keyring.Forgets = true;
        var store = Store();

        Assert.Equal("abc", store.Get("token"));
        store.Set("key", "xyz");

        Assert.Equal("abc", File().Get("token"));
        Assert.Equal("xyz", File().Get("key"));
        Assert.Equal("xyz", store.Get("key"));
    }

    [Fact]
    public void ASecretWrittenWhileTheKeyringWasLockedReplacesTheOlderOne()
    {
        Store().Set("token", "old");
        keyring.State = KeyringState.Closed;
        var locked = Store();
        Assert.Null(locked.Get("token"));
        locked.Set("token", "new");
        Assert.Equal("new", locked.Get("token"));
        Assert.Equal("old", keyring.Kept["token"]);

        keyring.State = KeyringState.Open;

        Assert.Equal("new", Store().Get("token"));
        Assert.Equal("new", keyring.Kept["token"]);
        Assert.False(System.IO.File.Exists(FilePath));
    }

    [Fact]
    public void ASecretDeletedWhileTheKeyringWasLockedIsDeletedThereLater()
    {
        Store().Set("token", "old");
        keyring.State = KeyringState.Closed;
        var locked = Store();
        locked.Delete("token");
        Assert.Null(locked.Get("token"));

        keyring.State = KeyringState.Open;

        Assert.Null(Store().Get("token"));
        Assert.Empty(keyring.Kept);
        Assert.False(System.IO.File.Exists(FilePath));
    }

    [Fact]
    public void DeletingRemovesTheSecretFromBothPlaces()
    {
        var store = Store();
        store.Set("token", "abc");

        store.Delete("token");

        Assert.Null(store.Get("token"));
        Assert.Empty(keyring.Kept);
        Assert.False(System.IO.File.Exists(FilePath));
    }

    [Fact]
    public void WithNoKeyringADeletedSecretLeavesNothingBehind()
    {
        keyring.State = KeyringState.Absent;
        var store = Store();
        store.Set("token", "abc");

        store.Delete("token");

        Assert.Null(store.Get("token"));
        Assert.False(System.IO.File.Exists(FilePath));
    }

    [Fact]
    public void TheLogNeverHoldsASecret()
    {
        File().Set("token", "abc-secret");
        var store = Store();
        store.Get("token");
        store.Set("key", "xyz-secret");
        keyring.Refuses = true;
        store.Set("other", "pqr-secret");

        Assert.Contains(log.Lines, line => line.Contains("did not keep other"));
        Assert.DoesNotContain(log.Lines, line => line.Contains("abc-") || line.Contains("xyz-") || line.Contains("pqr-"));
    }
}
