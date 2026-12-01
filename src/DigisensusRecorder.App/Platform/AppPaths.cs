namespace DigisensusRecorder.App;

public static class AppPaths
{
    public const string AppName = "Digisensus Recorder";
    public const string FolderName = "digisensus-recorder";
    public const string AppId = "com.digisensus.recorder";

    public static string Recordings { get; } =
        Path.Combine(Given("XDG_MUSIC_DIR") ?? Standard(Environment.SpecialFolder.MyMusic, "Music"), AppName);

    public static string DataRoot { get; } =
        Given("XDG_DATA_HOME") ?? Standard(Environment.SpecialFolder.LocalApplicationData, ".local", "share");

    public static string Data { get; } = Path.Combine(DataRoot, FolderName);

    public static string Settings => Path.Combine(Data, "settings.json");

    public static string Secrets => Path.Combine(Data, "secrets.json");

    public static string Log => Path.Combine(Data, Core.FileLog.FileName);

    public static string Trash => Path.Combine(DataRoot, "Trash");

    public static string Runtime { get; } =
        Path.Combine(Given("XDG_RUNTIME_DIR") ?? Path.Combine(Path.GetTempPath(), $"runtime-{Environment.UserName}"), FolderName);

    public static string Autostart { get; } = Path.Combine(
        Given("XDG_CONFIG_HOME") ?? Path.Combine(Home, ".config"),
        "autostart",
        AppId + ".desktop");

    private static string Home =>
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify);

    private static string Standard(Environment.SpecialFolder folder, params string[] underHome)
    {
        var path = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
        return Path.IsPathRooted(path) ? path : Path.Combine([Home, .. underHome]);
    }

    private static string? Given(string variable) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } folder && Path.IsPathRooted(folder) ? folder : null;
}
