using System.Globalization;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class LinuxMachine : IHardwareIdentity, IMachineDescription, ISystemLanguages
{
    private static readonly string[] MachineIdFiles = ["/etc/machine-id", "/var/lib/dbus/machine-id"];
    private static readonly string[] ReleaseFiles = ["/etc/os-release", "/usr/lib/os-release"];
    private static readonly string[] ProcessorFields = ["model name", "Model", "Hardware"];
    private static readonly string[] LanguageVariables = ["LC_ALL", "LC_MESSAGES", "LANG"];

    public string? HardwareId { get; } = MachineIdFiles.Select(FirstLine).FirstOrDefault(id => id is not null);

    public string DeviceName => Environment.MachineName;

    public string? MachineModel { get; } = FirstLine("/sys/class/dmi/id/product_name") ?? FirstLine("/sys/firmware/devicetree/base/model");

    public string? ProcessorName { get; } = Processor(Lines("/proc/cpuinfo"));

    public string? OperatingSystem { get; } =
        ReleaseFiles.Select(file => DistributionName(Lines(file))).FirstOrDefault(name => name is not null) ?? LinuxAppInfo.OperatingSystem;

    public IReadOnlyList<string> PreferredLanguages { get; } = Languages(Environment.GetEnvironmentVariable);

    public static string? DistributionName(IReadOnlyList<string> release)
    {
        var fields = Fields(release, '=');
        if (fields.GetValueOrDefault("NAME") is not { Length: > 0 } name) return fields.GetValueOrDefault("PRETTY_NAME") is { Length: > 0 } pretty ? pretty : null;
        return fields.GetValueOrDefault("VERSION_ID") is { Length: > 0 } version ? $"{name} {version}" : name;
    }

    public static string? Processor(IReadOnlyList<string> description)
    {
        var fields = Fields(description, ':');
        return ProcessorFields.Select(field => fields.GetValueOrDefault(field)).FirstOrDefault(value => value is { Length: > 0 });
    }

    public static IReadOnlyList<string> Languages(Func<string, string?> variable)
    {
        var shown = CultureInfo.CurrentUICulture.Name;
        List<string> wanted = shown.Length > 0 ? [shown] : [];
        var listed = (variable("LANGUAGE") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Concat(LanguageVariables.Select(variable).OfType<string>());
        foreach (var locale in listed)
        {
            if (LanguageTag(locale) is { } tag && !wanted.Contains(tag, StringComparer.OrdinalIgnoreCase)) wanted.Add(tag);
        }
        return wanted.Count > 0 ? wanted : ["en"];
    }

    public static string? LanguageTag(string locale)
    {
        var name = locale.Split('.', '@')[0].Replace('_', '-');
        return name.Length == 0 || name is "C" or "POSIX" ? null : name;
    }

    private static Dictionary<string, string> Fields(IReadOnlyList<string> lines, char separator)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            var at = line.IndexOf(separator);
            if (at <= 0) continue;
            fields.TryAdd(line[..at].Trim(), line[(at + 1)..].Trim().Trim('"'));
        }
        return fields;
    }

    private static string? FirstLine(string file) =>
        Lines(file).FirstOrDefault()?.Trim('\0', ' ', '\t') is { Length: > 0 } text ? text : null;

    private static IReadOnlyList<string> Lines(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllLines(file) : [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return [];
        }
    }
}
