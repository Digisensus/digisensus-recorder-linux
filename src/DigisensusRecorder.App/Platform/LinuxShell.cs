using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class LinuxShell : IFileTrash, ILinkOpener
{
    private const string Opener = "xdg-open";
    private static readonly string[] OpenedSchemes = ["https", "http", "mailto", "appstream"];

    public void Trash(string path) => MoveToTrash(path, AppPaths.Trash);

    public static void MoveToTrash(string path, string trash)
    {
        if (!File.Exists(path)) return;
        var files = Path.Combine(trash, "files");
        var notes = Path.Combine(trash, "info");
        Directory.CreateDirectory(files);
        Directory.CreateDirectory(notes);
        var name = UnusedName(Path.GetFileName(path), files, notes);
        var note = Path.Combine(notes, name + TrashNote.Extension);
        File.WriteAllText(note, TrashNote.For(Path.GetFullPath(path), DateTime.Now));
        try
        {
            File.Move(path, Path.Combine(files, name));
        }
        catch
        {
            File.Delete(note);
            throw;
        }
    }

    public void Open(string link)
    {
        if (Uri.TryCreate(link, UriKind.Absolute, out var address) && OpenedSchemes.Contains(address.Scheme)) Start(link);
    }

    public void OpenFile(string path) => Start(path);

    public static void Reveal(string path) =>
        Start(Directory.Exists(path) ? path : Path.GetDirectoryName(path) ?? path);

    private static string UnusedName(string name, string files, string notes)
    {
        string Candidate(int attempt) => attempt == 1
            ? name
            : $"{Path.GetFileNameWithoutExtension(name)}.{attempt.ToString(CultureInfo.InvariantCulture)}{Path.GetExtension(name)}";
        var attempt = 1;
        while (File.Exists(Path.Combine(files, Candidate(attempt))) || File.Exists(Path.Combine(notes, Candidate(attempt) + TrashNote.Extension))) attempt += 1;
        return Candidate(attempt);
    }

    private static void Start(string target)
    {
        try
        {
            var opener = new ProcessStartInfo(Opener) { UseShellExecute = false };
            opener.ArgumentList.Add(target);
            using var started = Process.Start(opener);
        }
        catch (Exception error) when (error is Win32Exception or FileNotFoundException or InvalidOperationException)
        {
        }
    }
}
