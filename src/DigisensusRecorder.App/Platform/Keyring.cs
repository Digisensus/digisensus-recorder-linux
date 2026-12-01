namespace DigisensusRecorder.App;

public enum KeyringState
{
    Open,
    Closed,
    Absent,
}

public sealed class KeyringException(string message, Exception? cause = null) : Exception(message, cause);

public interface IKeyring
{
    KeyringState State { get; }

    string? Get(string key);

    void Set(string key, string value);

    void Delete(string key);
}
