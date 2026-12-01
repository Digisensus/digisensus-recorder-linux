namespace DigisensusRecorder.Capture;

public abstract record AudioSource
{
    public sealed record Application(uint ProcessId, string ExecutableName) : AudioSource;

    public sealed record SystemAudio : AudioSource;
}

public sealed record DetectedCall(string Label, AudioSource Source);

public static class CallDetector
{
    private sealed record KnownApp(string Binary, string Label, bool IsBrowser = false);

    private static readonly KnownApp[] KnownApps =
    [
        new("zoom", "Zoom"),
        new("zoom.real", "Zoom"),
        new("teams", "Teams"),
        new("teams-for-linux", "Teams"),
        new("slack", "Slack"),
        new("discord", "Discord"),
        new("discordcanary", "Discord"),
        new("vesktop", "Discord"),
        new("webex", "Webex"),
        new("ciscocollabhost", "Webex"),
        new("skypeforlinux", "Skype"),
        new("telegram-desktop", "Telegram"),
        new("telegram", "Telegram"),
        new("signal-desktop", "Signal"),
        new("viber", "Viber"),
        new("element-desktop", "Element"),
        new("jitsi-meet", "Jitsi"),
        new("mumble", "Mumble"),
        new("chrome", "Chrome", IsBrowser: true),
        new("chromium", "Chromium", IsBrowser: true),
        new("chromium-browser", "Chromium", IsBrowser: true),
        new("msedge", "Edge", IsBrowser: true),
        new("brave", "Brave", IsBrowser: true),
        new("firefox", "Firefox", IsBrowser: true),
        new("firefox-bin", "Firefox", IsBrowser: true),
        new("firefox-esr", "Firefox", IsBrowser: true),
        new("librewolf", "LibreWolf", IsBrowser: true),
        new("zen", "Zen", IsBrowser: true),
        new("opera", "Opera", IsBrowser: true),
        new("vivaldi-bin", "Vivaldi", IsBrowser: true),
    ];

    private static readonly (string Keyword, string Label)[] WebMeetings =
    [
        ("Meet", "Meet"), ("Zoom", "Zoom"), ("Microsoft Teams", "Teams"), ("Whereby", "Whereby"),
        ("Jitsi", "Jitsi"), ("Webex", "Webex"), ("Slack", "Slack"), ("Discord", "Discord"),
    ];

    public static DetectedCall? CurrentCall()
    {
        var recording = MicrophoneUse.Recording();
        if (recording.Count == 0) return null;

        if (Environment.GetEnvironmentVariable("DSREC_DETECT_PROCESS") is { Length: > 0 } test)
        {
            foreach (var session in recording)
            {
                if (SameBinary(session.Binary, test))
                {
                    return new DetectedCall("Test", new AudioSource.Application(session.ProcessId, session.Binary));
                }
            }
        }

        foreach (var session in recording)
        {
            if (KnownApps.FirstOrDefault(known => SameBinary(session.Binary, known.Binary)) is not { } app) continue;
            var label = app.IsBrowser ? WebMeetingLabel(session.Binary, recording) ?? app.Label : app.Label;
            return new DetectedCall(label, new AudioSource.Application(session.ProcessId, session.Binary));
        }
        return null;
    }

    public static string? LabelForWindowTitles(IEnumerable<string> titles)
    {
        var all = titles.ToList();
        foreach (var (keyword, label) in WebMeetings)
        {
            if (all.Any(title => title.Contains(keyword, StringComparison.Ordinal))) return label;
        }
        return null;
    }

    public static IReadOnlyList<string> PageTitles(string binary) => BrowserTitles.Of(binary);

    internal static bool SameBinary(string name, string other) =>
        name.Length > 0 && string.Equals(name, other, StringComparison.OrdinalIgnoreCase);

    private static string? WebMeetingLabel(string binary, IReadOnlyList<MicrophoneSession> recording)
    {
        var streams = recording.Where(session => SameBinary(session.Binary, binary)).Select(session => session.MediaName)
            .Concat(PulseConnection.Shared.PlaybackStreams()
                .Where(stream => SameBinary(stream.Binary, binary))
                .Select(stream => stream.MediaName));
        return LabelForWindowTitles(streams) ?? LabelForWindowTitles(BrowserTitles.Of(binary));
    }
}
