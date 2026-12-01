using DigisensusRecorder.App;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.Shots;

public static class StandInHome
{
    private static readonly string[] DemoData = ["Library", "Application Support", "Digisensus Recorder"];
    private static readonly string[] DemoRecordings = ["Music", "Digisensus Recorder"];

    public static bool IsSafe(string home)
    {
        var real = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        var asked = Path.TrimEndingDirectorySeparator(home);
        return asked != Path.TrimEndingDirectorySeparator(real) && asked != Path.GetPathRoot(asked) && !real.StartsWith(asked + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    public static void Use(string home, string server)
    {
        Directory.CreateDirectory(home);
        Environment.SetEnvironmentVariable("HOME", home);
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(home, ".local", "share"));
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(home, ".config"));
        Environment.SetEnvironmentVariable("XDG_RUNTIME_DIR", Path.Combine(home, ".run"));
        Environment.SetEnvironmentVariable("XDG_MUSIC_DIR", Path.Combine(home, "Music"));
        Environment.SetEnvironmentVariable("DIGISENSUS_SERVER", server);
        Environment.SetEnvironmentVariable("DSREC_DEMO", "1");
    }

    public static IReadOnlyList<string> PathsOutside(string home)
    {
        string[] used = [AppPaths.Data, AppPaths.Recordings, AppPaths.Trash, AppPaths.Runtime, AppPaths.Autostart];
        var inside = Path.TrimEndingDirectorySeparator(home) + Path.DirectorySeparatorChar;
        return [.. used.Where(path => !Path.GetFullPath(path).StartsWith(inside, StringComparison.Ordinal))];
    }

    public static void CopyDemo(string demo)
    {
        if (File.Exists(Path.Combine(AppPaths.Data, AppDatabase.FileName))) return;
        Copy(Path.Combine([demo, .. DemoData]), AppPaths.Data);
        Copy(Path.Combine([demo, .. DemoRecordings]), AppPaths.Recordings);
    }

    private static void Copy(string from, string to)
    {
        if (!Directory.Exists(from)) throw new DirectoryNotFoundException($"{from} is not there.");
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true);
    }
}
