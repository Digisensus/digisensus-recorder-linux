namespace DigisensusRecorder.App;

public sealed record DesktopFolders(string Applications, string Icons, string Commands, string OwnCommands, string Autostart)
{
    public static DesktopFolders OfThisUser { get; } = new(
        Path.Combine(AppPaths.DataRoot, "applications"),
        Path.Combine(AppPaths.DataRoot, "icons", "hicolor", "256x256", "apps"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify), ".local", "bin"),
        Path.Combine(AppPaths.Data, "bin"),
        AppPaths.Autostart);
}
