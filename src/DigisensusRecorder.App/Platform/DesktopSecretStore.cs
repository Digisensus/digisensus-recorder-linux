using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class DesktopSecretStore(IKeyring keyring, FileSecretStore file, IAppLog log) : ISecretStore, IDisposable
{
    private const string Deleted = "";

    private readonly Lock gate = new();
    private readonly Dictionary<string, string?> inKeyring = [];
    private KeyringState? said;

    public static DesktopSecretStore Open(string path, IAppLog log) =>
        new(new SecretServiceKeyring(AppPaths.AppId, Path.GetDirectoryName(Path.GetFullPath(path)) ?? ""), new FileSecretStore(path), log);

    public string? Get(string key)
    {
        lock (gate)
        {
            MoveFromFile();
            if (file.Get(key) is { } waiting) return waiting == Deleted ? null : waiting;
            if (inKeyring.TryGetValue(key, out var known)) return known;
            if (State() != KeyringState.Open) return null;
            try
            {
                return inKeyring[key] = keyring.Get(key);
            }
            catch (KeyringException error)
            {
                log.Write($"secrets: the keyring did not give {key}: {error.Message}");
                return null;
            }
        }
    }

    public void Set(string key, string value)
    {
        lock (gate)
        {
            if (Keep(key, value)) file.Delete(key);
            else file.Set(key, value);
        }
    }

    public void Delete(string key)
    {
        lock (gate)
        {
            if (State() == KeyringState.Absent || Forget(key)) file.Delete(key);
            else file.Set(key, Deleted);
        }
    }

    public void Dispose() => (keyring as IDisposable)?.Dispose();

    private KeyringState State()
    {
        var state = keyring.State;
        if (state == said) return state;
        said = state;
        log.Write(state switch
        {
            KeyringState.Open => "secrets: kept in the desktop keyring",
            KeyringState.Closed => "secrets: the desktop keyring is locked or does not answer, so the secrets file is used",
            _ => "secrets: no desktop keyring answers, so the secrets file is used",
        });
        return state;
    }

    private bool Keep(string key, string value)
    {
        if (State() != KeyringState.Open) return false;
        try
        {
            inKeyring.Remove(key);
            keyring.Set(key, value);
            if (keyring.Get(key) != value) throw new KeyringException("it gave back something else");
            inKeyring[key] = value;
            return true;
        }
        catch (KeyringException error)
        {
            log.Write($"secrets: the keyring did not keep {key}: {error.Message}");
            return false;
        }
    }

    private bool Forget(string key)
    {
        if (State() != KeyringState.Open) return false;
        try
        {
            inKeyring.Remove(key);
            keyring.Delete(key);
            inKeyring[key] = null;
            return true;
        }
        catch (KeyringException error)
        {
            log.Write($"secrets: the keyring did not delete {key}: {error.Message}");
            return false;
        }
    }

    private void MoveFromFile()
    {
        var waiting = file.All();
        if (waiting.Count == 0 || State() != KeyringState.Open) return;
        var moved = 0;
        foreach (var (key, value) in waiting)
        {
            if (!(value == Deleted ? Forget(key) : Keep(key, value))) break;
            file.Delete(key);
            moved++;
        }
        if (moved > 0) log.Write($"secrets: moved {moved} from the secrets file into the desktop keyring");
    }
}
