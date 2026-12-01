using System.Text.Json;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class FileSecretStore(string path) : ISecretStore
{
    private const int ReadAttempts = 3;
    private static readonly TimeSpan BetweenAttempts = TimeSpan.FromMilliseconds(40);

    private readonly Lock gate = new();
    private Dictionary<string, string>? secrets;

    public string? Get(string key)
    {
        lock (gate) return (secrets ??= Read())?.GetValueOrDefault(key);
    }

    public IReadOnlyDictionary<string, string> All()
    {
        lock (gate) return new Dictionary<string, string>((secrets ??= Read()) ?? []);
    }

    public void Set(string key, string value)
    {
        lock (gate)
        {
            Stored()[key] = value;
            Save();
        }
    }

    public void Delete(string key)
    {
        lock (gate)
        {
            if (Stored().Remove(key)) Save();
        }
    }

    private Dictionary<string, string> Stored() =>
        secrets ??= Read() ?? throw new IOException($"{Path.GetFileName(path)} could not be read, so it was left as it is.");

    private Dictionary<string, string>? Read()
    {
        for (var attempt = 1; attempt <= ReadAttempts; attempt++)
        {
            try
            {
                if (!File.Exists(path)) return [];
                return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllBytes(path)) ?? [];
            }
            catch (JsonException)
            {
                return [];
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (attempt < ReadAttempts) Thread.Sleep(BetweenAttempts);
            }
        }
        return null;
    }

    private void Save()
    {
        if (secrets is { Count: 0 })
        {
            File.Delete(path);
            return;
        }
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        PrivateFiles.Write(path, JsonSerializer.SerializeToUtf8Bytes(secrets));
    }
}
