namespace DigisensusRecorder.App;

public static class LinuxStrings
{
    public const string Set = "LinuxStrings";

    public static Stream? In(string language) => typeof(LinuxStrings).Assembly.GetManifestResourceStream($"{Set}.{language}.json");
}
