using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class LinuxAppInfo : IAppInfo
{
    public const string LinuxDirect = "linux-direct";
    public const string LinuxFlatpak = "linux-flatpak";
    public const string SourceFile = "install-source";

    public string Version { get; } = AssemblyVersion().ToString(3);

    public string Build { get; } = Math.Max(1, AssemblyVersion().Revision).ToString(CultureInfo.InvariantCulture);

    public string Distribution { get; } = RunsInFlatpak
        ? LinuxFlatpak
        : InstallSource.Distribution(LinuxDirect, "linux", WrittenSource(AppContext.BaseDirectory));

    public bool IsUpdatedFromOutside => Distribution != LinuxDirect;

    public bool HasStorePage => Distribution == LinuxFlatpak;

    public string UpdatePublicKey { get; } = typeof(LinuxAppInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == "UpdatePublicKey")?.Value ?? "";

    public static string OperatingSystem => $"Linux {Environment.OSVersion.Version.ToString(3)}";

    public static string Architecture => RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "arm64" : "x64";

    public static string? WrittenSource(string folder)
    {
        try
        {
            return File.ReadLines(Path.Combine(folder, SourceFile)).FirstOrDefault();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool RunsInFlatpak =>
        Environment.GetEnvironmentVariable("FLATPAK_ID") is { Length: > 0 } || File.Exists("/.flatpak-info");

    private static Version AssemblyVersion() => typeof(LinuxAppInfo).Assembly.GetName().Version ?? new Version(0, 1, 0, 1);
}
