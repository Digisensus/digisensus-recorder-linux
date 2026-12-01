using System.Text;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class DesktopIntegration(AppImageRun run, DesktopFolders folders)
{
    public const string CommandName = "recorder";
    public const string OursMark = "X-DigisensusRecorder-AppImage=true";

    private const string ExecKey = "Exec=";
    private const string TryExecKey = "TryExec=";
    private const UnixFileMode RunnableByAll =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
    private static readonly string[] SwitchedOff = ["Hidden=true", "X-GNOME-Autostart-enabled=false"];
    private static readonly UTF8Encoding Plain = new(encoderShouldEmitUTF8Identifier: false);

    public static DesktopIntegration? Current { get; } =
        AppImageRun.Current is { } run ? new DesktopIntegration(run, DesktopFolders.OfThisUser) : null;

    public string Launcher => Path.Combine(folders.Applications, AppPaths.AppId + ".desktop");

    public string Icon => Path.Combine(folders.Icons, AppPaths.AppId + ".png");

    public string OwnCommand => Path.Combine(folders.OwnCommands, CommandName);

    public string SharedCommand => Path.Combine(folders.Commands, CommandName);

    public string Command => new FileInfo(SharedCommand).LinkTarget == OwnCommand ? SharedCommand : OwnCommand;

    public IReadOnlyList<string> Refresh()
    {
        if (run.Image.Any(char.IsControl)) return ["the AppImage's path cannot be written into a launcher"];
        var failures = new List<string>();
        foreach (var (name, step) in new (string, Action)[]
        {
            ("launcher", KeepLauncher), ("icon", KeepIcon), ("command", KeepCommand), ("login item", KeepLoginItem),
        })
        {
            try
            {
                step();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                failures.Add($"{name}: {error.Message}");
            }
        }
        return failures;
    }

    public static string LauncherText(IEnumerable<string> packaged, string image)
    {
        var text = new StringBuilder();
        var marked = false;
        foreach (var line in packaged.Select(line => line.TrimEnd()))
        {
            if (line.StartsWith(TryExecKey, StringComparison.Ordinal) || line == OursMark) continue;
            if (!line.StartsWith(ExecKey, StringComparison.Ordinal))
            {
                text.Append(line).Append('\n');
                continue;
            }
            text.Append(ExecKey).Append(LoginItem.Quoted(image)).Append(ArgumentsOf(line[ExecKey.Length..])).Append('\n');
            if (marked) continue;
            text.Append(TryExecKey).Append(image.Replace("\\", "\\\\", StringComparison.Ordinal)).Append('\n');
            text.Append(OursMark).Append('\n');
            marked = true;
        }
        return text.ToString();
    }

    public static string CommandText(string image) =>
        $"#!/bin/sh\nexec '{image.Replace("'", "'\\''", StringComparison.Ordinal)}' {CommandName} \"$@\"\n";

    private static string ArgumentsOf(string command)
    {
        var end = command.IndexOf(' ', StringComparison.Ordinal);
        return end < 0 ? "" : command[end..];
    }

    private void KeepLauncher()
    {
        var packaged = Path.Combine(run.Mount, AppPaths.AppId + ".desktop");
        if (!File.Exists(packaged) || (File.Exists(Launcher) && !IsOurs(Launcher))) return;
        if (AnotherLauncherStartsTheImage()) File.Delete(Launcher);
        else WriteIfChanged(Launcher, Plain.GetBytes(LauncherText(File.ReadAllLines(packaged), run.Image)));
    }

    private void KeepIcon()
    {
        var packaged = Path.Combine(run.Mount, AppPaths.AppId + ".png");
        if (File.Exists(packaged)) WriteIfChanged(Icon, File.ReadAllBytes(packaged));
    }

    private void KeepCommand()
    {
        if (WriteIfChanged(OwnCommand, Plain.GetBytes(CommandText(run.Image))) || File.GetUnixFileMode(OwnCommand) != RunnableByAll)
        {
            File.SetUnixFileMode(OwnCommand, RunnableByAll);
        }
        var shared = new FileInfo(SharedCommand);
        if (shared.LinkTarget is not null || shared.Exists) return;
        Directory.CreateDirectory(folders.Commands);
        File.CreateSymbolicLink(SharedCommand, OwnCommand);
    }

    private void KeepLoginItem()
    {
        if (!File.Exists(folders.Autostart)) return;
        var lines = File.ReadAllLines(folders.Autostart).Select(line => line.Trim()).ToList();
        if (lines.Any(line => SwitchedOff.Contains(line, StringComparer.OrdinalIgnoreCase))) return;
        var starts = lines.FirstOrDefault(line => line.StartsWith(ExecKey, StringComparison.Ordinal));
        if (starts is null || !starts.EndsWith(" " + LoginItem.Argument, StringComparison.Ordinal)) return;
        if (starts.Contains(LoginItem.Quoted(run.Image), StringComparison.Ordinal)) return;
        WriteIfChanged(folders.Autostart, Plain.GetBytes(LoginItem.Entry(run.Image)));
    }

    private bool AnotherLauncherStartsTheImage()
    {
        if (!Directory.Exists(folders.Applications)) return false;
        foreach (var other in Directory.EnumerateFiles(folders.Applications, "*.desktop"))
        {
            if (other == Launcher) continue;
            try
            {
                if (File.ReadLines(other).Any(line =>
                    line.StartsWith(ExecKey, StringComparison.Ordinal) && line.Contains(run.Image, StringComparison.Ordinal))) return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
            }
        }
        return false;
    }

    private static bool IsOurs(string launcher) => File.ReadLines(launcher).Any(line => line.Trim() == OursMark);

    private static bool WriteIfChanged(string path, byte[] contents)
    {
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(contents)) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var partial = path + ".part";
        File.WriteAllBytes(partial, contents);
        File.Move(partial, path, overwrite: true);
        return true;
    }
}
