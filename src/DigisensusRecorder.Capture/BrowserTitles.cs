namespace DigisensusRecorder.Capture;

internal static class BrowserTitles
{
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BusPatience = TimeSpan.FromSeconds(1);

    private static readonly TitleCache Cache = new(LookUp, Patience, Fresh);

    public static IReadOnlyList<string> Of(string binary) => Cache.Of(binary);

    private static IReadOnlyList<string> LookUp(string binary)
    {
        bool IsOwner(uint processId) => CallDetector.SameBinary(ProcessBinary.Of(processId), binary);
        return [.. MediaSessions.Titles(IsOwner, BusPatience), .. XWindows.Titles(IsOwner)];
    }
}
