using System.Globalization;

namespace DigisensusRecorder.App;

public static class TrashNote
{
    public const string Extension = ".trashinfo";

    public static string For(string path, DateTime deleted) =>
        string.Join('\n',
            "[Trash Info]",
            $"Path={Escaped(path)}",
            $"DeletionDate={deleted.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)}",
            "");

    public static string Escaped(string path) =>
        string.Join('/', path.Split('/').Select(Uri.EscapeDataString));
}
