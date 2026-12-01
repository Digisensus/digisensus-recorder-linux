using Avalonia.Controls;
using Avalonia.Input.Platform;

namespace DigisensusRecorder.App;

public static class Pasteboard
{
    private static TopLevel? owner;

    public static void Use(TopLevel window) => owner = window;

    public static bool Copy(string text)
    {
        if (text.Length == 0 || owner?.Clipboard is not { } clipboard) return false;
        _ = CopyAsync(clipboard, text);
        return true;
    }

    private static async Task CopyAsync(IClipboard clipboard, string text)
    {
        try
        {
            await clipboard.SetTextAsync(text);
        }
        catch (Exception error) when (error is InvalidOperationException or TimeoutException or IOException)
        {
        }
    }
}
