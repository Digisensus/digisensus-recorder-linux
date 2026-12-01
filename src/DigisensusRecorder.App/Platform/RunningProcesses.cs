using System.Globalization;

namespace DigisensusRecorder.App;

public static class RunningProcesses
{
    private const string Table = "/proc";

    public static IReadOnlyList<uint> Named(string binary)
    {
        var found = new List<uint>();
        if (binary.Length == 0 || !Directory.Exists(Table)) return found;
        foreach (var entry in Directory.EnumerateDirectories(Table))
        {
            if (!uint.TryParse(Path.GetFileName(entry), NumberStyles.None, CultureInfo.InvariantCulture, out var processId)) continue;
            if (string.Equals(BinaryOf(entry), binary, StringComparison.OrdinalIgnoreCase)) found.Add(processId);
        }
        return found;
    }

    private static string? BinaryOf(string entry)
    {
        try
        {
            return Path.GetFileName(File.ResolveLinkTarget(Path.Combine(entry, "exe"), returnFinalTarget: false)?.FullName);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
