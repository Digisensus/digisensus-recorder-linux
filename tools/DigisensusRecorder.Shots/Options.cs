using System.Globalization;

namespace DigisensusRecorder.Shots;

public sealed record Options(
    string Home,
    string Output,
    string View,
    string? Context,
    string? Demo,
    int Width,
    int Height,
    bool Dark,
    string Language,
    double Scale,
    int? Call,
    string? Tab,
    string? Settings,
    string? Query,
    double? Position,
    IReadOnlyList<(double X, double Y)> Clicks,
    string Server,
    int Step,
    string? Choice,
    string? Prompt,
    bool Tray,
    bool OnboardingIsDue)
{
    public const string Usage =
        """
        recorder-shots --home <folder> --out <file.png> [options]

          --home <folder>      stands in for the home folder: settings, database and recordings live under it
          --out <file.png>     where the picture goes
          --view <name>        main (default): the main window on its own
                               app: the whole app as it starts, with its services running
                               theme: every shared style, colour and icon
                               or a class of the app, such as Sidebar or CallDetailView
          --context <path>     the view's DataContext, a property path from Library or Services (default Library)
          --demo <folder>      copy a demo library (a home with Music and Library/Application Support) into --home once
          --size <W>x<H>       window size in points (default 1240x800)
          --theme light|dark   (default light)
          --language <code>    app language, for example lt, de or ar (default en)
          --scale <number>     pixels per point (default 1)
          --call <number>      select this call of the list, counting from 1 (main view)
          --tab Summary|Transcript|Notes   the call's tab (main view)
          --settings General|AI|Advanced|License   open Settings on this tab (main view and --view SettingsPage)
          --query <text>       search the call's transcript for this text (main view)
          --position <seconds> move the player to this time without playing (main view)
          --click <x>,<y>      click at this point of the window before the picture is taken; several
                               points joined with + are clicked one after another
          --server <url>       the server the app talks to (default: none); its messages and free-calls offer are fetched first
          --step <0-5>         the step OnboardingWindow opens on (default 1)
          --ai Account|Own|Skip   the choice on the onboarding step for transcripts (default Account)
          --tray yes           OnboardingWindow as on a desktop that shows tray icons
          --prompt Pitch|Languages|SignIn   open the free-calls offer on this page (main view)
          --onboarding due     leave the first start as it is (app view; by default the introduction counts as done)
        """;

    private const string NoServer = "http://127.0.0.1:9";

    public bool HasServer => Server != NoServer;

    public static Options? Parse(IReadOnlyList<string> arguments)
    {
        var given = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index + 1 < arguments.Count; index += 2)
        {
            if (!arguments[index].StartsWith("--", StringComparison.Ordinal)) return null;
            given[arguments[index][2..]] = arguments[index + 1];
        }
        if (arguments.Count % 2 != 0 || !given.TryGetValue("home", out var home) || !given.TryGetValue("out", out var output)) return null;
        var size = given.GetValueOrDefault("size", "1240x800").Split('x');
        if (size.Length != 2 || !int.TryParse(size[0], out var width) || !int.TryParse(size[1], out var height)) return null;
        if (!double.TryParse(given.GetValueOrDefault("scale", "1"), NumberStyles.Float, CultureInfo.InvariantCulture, out var scale)) return null;
        int? call = given.TryGetValue("call", out var chosen) && int.TryParse(chosen, out var number) ? number : null;
        double? position = given.TryGetValue("position", out var moved) && double.TryParse(moved, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ? seconds : null;
        if (Points(given.GetValueOrDefault("click", "")) is not { } clicks) return null;
        return new Options(
            Path.GetFullPath(home),
            Path.GetFullPath(output),
            given.GetValueOrDefault("view", "main"),
            given.GetValueOrDefault("context"),
            given.TryGetValue("demo", out var demo) ? Path.GetFullPath(demo) : null,
            width,
            height,
            given.GetValueOrDefault("theme", "light") == "dark",
            given.GetValueOrDefault("language", "en"),
            scale,
            call,
            given.GetValueOrDefault("tab"),
            given.GetValueOrDefault("settings"),
            given.GetValueOrDefault("query"),
            position,
            clicks,
            given.GetValueOrDefault("server", NoServer),
            given.TryGetValue("step", out var step) && int.TryParse(step, out var shownStep) ? shownStep : 1,
            given.GetValueOrDefault("ai"),
            given.GetValueOrDefault("prompt"),
            given.GetValueOrDefault("tray") == "yes",
            given.GetValueOrDefault("onboarding") == "due");
    }

    private static IReadOnlyList<(double X, double Y)>? Points(string text)
    {
        var points = new List<(double X, double Y)>();
        foreach (var point in text.Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = point.Split(',');
            if (parts.Length != 2
                || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) return null;
            points.Add((x, y));
        }
        return points;
    }
}
