using System.Text;

namespace DigisensusRecorder.App;

public static class LoginItem
{
    public const string Argument = "--launched-at-login";

    private const string ExecKey = "Exec=";
    private static readonly string[] SwitchedOff = ["Hidden=true", "X-GNOME-Autostart-enabled=false"];

    public static bool IsEnabled
    {
        get
        {
            try
            {
                if (!File.Exists(AppPaths.Autostart)) return false;
                var lines = File.ReadAllLines(AppPaths.Autostart).Select(line => line.Trim()).ToList();
                if (lines.Any(line => SwitchedOff.Contains(line, StringComparer.OrdinalIgnoreCase))) return false;
                return lines.Any(line => line.StartsWith(ExecKey, StringComparison.Ordinal) && line.Contains(Quoted(ExecutablePath), StringComparison.Ordinal));
            }
            catch (Exception error) when (IsFileFailure(error))
            {
                return false;
            }
        }
    }

    public static bool WasUsed(IEnumerable<string> arguments) => arguments.Contains(Argument, StringComparer.OrdinalIgnoreCase);

    public static void Set(bool enabled)
    {
        if (!enabled)
        {
            File.Delete(AppPaths.Autostart);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.Autostart)!);
        File.WriteAllText(AppPaths.Autostart, Entry(ExecutablePath), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static bool IsFileFailure(Exception error) => error is UnauthorizedAccessException or IOException;

    public static string Entry(string executable) =>
        string.Join('\n',
            "[Desktop Entry]",
            "Type=Application",
            $"Name={AppPaths.AppName}",
            $"{ExecKey}{Quoted(executable)} {Argument}",
            "Terminal=false",
            "X-GNOME-Autostart-enabled=true",
            "");

    public static string Quoted(string executable)
    {
        var quoted = new StringBuilder("\"");
        foreach (var character in executable)
        {
            if (character is '"' or '`' or '$' or '\\') quoted.Append('\\');
            quoted.Append(character == '%' ? "%%" : character.ToString());
        }
        return quoted.Append('"').ToString();
    }

    public static string ExecutablePath => Core.AppImageRun.Current?.Image ?? Environment.ProcessPath ?? "";
}
