using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace DigisensusRecorder.App;

public static class AppIcon
{
    private static readonly Uri Source = new("avares://digisensus-recorder/Assets/AppIcon.png");
    private static IImage? large;

    public static IImage Large => large ??= Load();

    private static Bitmap Load()
    {
        using var stream = AssetLoader.Open(Source);
        return new Bitmap(stream);
    }
}
