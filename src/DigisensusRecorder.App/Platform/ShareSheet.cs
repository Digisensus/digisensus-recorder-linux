namespace DigisensusRecorder.App;

public static class ShareSheet
{
    public static bool IsOffered => false;

    public static bool Show(string title, string text) => Pasteboard.Copy(text);
}
