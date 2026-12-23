using DigisensusRecorder.Core;

namespace DigisensusRecorder.Capture;

public abstract record AudioSource
{
    public sealed record Application(uint ProcessId, string ExecutableName) : AudioSource;

    public sealed record SystemAudio : AudioSource;
}

public sealed record DetectedCall(CallIdentity Identity, AudioSource Source)
{
    public string Label => Identity.Name;
}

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

    private static readonly HashSet<string> SystemPrograms = new(StringComparer.OrdinalIgnoreCase)
    {
        "pipewire", "pipewire-pulse", "wireplumber", "pulseaudio", "pavucontrol", "pavucontrol-qt", "pwvucontrol", "easyeffects",
        "gnome-shell", "gnome-control-center", "gnome-sound-recorder", "plasmashell", "systemsettings", "speech-dispatcher",
    };

    private static readonly HashSet<string> NamelessStreams = new(StringComparer.OrdinalIgnoreCase)
    {
        "", "Playback", "RecordStream", "AudioStream",
    };

    private static readonly WebCalls Web = new();

    public static bool IsBrowser(string key) => KnownApps.Any(app => app.IsBrowser && app.Label == key);

    public static IReadOnlyList<DetectedCall> CurrentCalls()
    {
        var recording = MicrophoneUse.Recording();
        if (recording.Count == 0) return [];
        return [.. TestCalls(recording)
            .Concat(recording.Select(session => CallIn(session, recording)).OfType<DetectedCall>())
            .DistinctBy(call => call.Identity.Key)];
    }

    public static string? LabelForWindowTitles(IEnumerable<string> titles) => WebCalls.MeetingIn(titles);

    public static IReadOnlyList<string> PageTitles(string binary) => BrowserTitles.Of(binary);

    internal static bool SameBinary(string name, string other) =>
        name.Length > 0 && string.Equals(name, other, StringComparison.OrdinalIgnoreCase);

    internal static CallIdentity? UnknownApp(string binary, string applicationName) =>
        binary.Length == 0 || SystemPrograms.Contains(binary)
            ? null
            : new CallIdentity(binary.ToLowerInvariant(), applicationName.Length > 0 ? applicationName : binary, binary, null);

    internal static IReadOnlyList<string> PageTitlesAmong(IEnumerable<string> streamNames) =>
        [.. streamNames.Where(name => !NamelessStreams.Contains(name))];

    private static IEnumerable<DetectedCall> TestCalls(IReadOnlyList<MicrophoneSession> recording)
    {
        if (Environment.GetEnvironmentVariable("DSREC_DETECT_PROCESS") is not { Length: > 0 } test) return [];
        return recording.Where(session => SameBinary(session.Binary, test))
            .Select(session => Call(new CallIdentity("Test", "Test", session.Binary, RecordingChoice.Record), session));
    }

    private static DetectedCall? CallIn(MicrophoneSession session, IReadOnlyList<MicrophoneSession> recording)
    {
        if (KnownApps.FirstOrDefault(known => SameBinary(session.Binary, known.Binary)) is not { } app)
        {
            return UnknownApp(session.Binary, session.ApplicationName) is { } unknown ? Call(unknown, session) : null;
        }
        return Call(app.IsBrowser
            ? Web.Identify(app.Label, session.Binary, TitlesOf(session.Binary, recording), DateTimeOffset.Now)
            : new CallIdentity(app.Label, app.Label, session.Binary, RecordingChoice.Record), session);
    }

    private static DetectedCall Call(CallIdentity identity, MicrophoneSession session) =>
        new(identity, new AudioSource.Application(session.ProcessId, session.Binary));

    private static IReadOnlyList<string> TitlesOf(string binary, IReadOnlyList<MicrophoneSession> recording)
    {
        var streams = recording.Where(session => SameBinary(session.Binary, binary)).Select(session => session.MediaName)
            .Concat(PulseConnection.Shared.PlaybackStreams()
                .Where(stream => SameBinary(stream.Binary, binary))
                .Select(stream => stream.MediaName));
        return [.. PageTitlesAmong(streams), .. BrowserTitles.Of(binary)];
    }
}
