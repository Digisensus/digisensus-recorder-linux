using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

namespace DigisensusRecorder.App;

public static class Palette
{
    private static readonly (string Name, uint Light, uint Dark)[] Colors =
    [
        ("Canvas", 0xFBFAF8, 0x1F1E1C),
        ("Sidebar", 0xF0EEEA, 0x262521),
        ("Card", 0xFFFFFF, 0x2C2B28),
        ("Border", 0xE3E0DA, 0x3D3B37),
        ("Fill", 0xF2F0EC, 0x363430),
        ("Track", 0xECE9E3, 0x3A3835),
        ("Ink", 0x1D1B18, 0xEDEAE4),
        ("Secondary", 0x5F5A52, 0xA9A39A),
        ("Tertiary", 0x6B665E, 0x8F8980),
        ("Strong", 0x1D1B18, 0xEDEAE4),
        ("OnStrong", 0xFFFFFF, 0x1D1B18),
        ("Record", 0xD6342C, 0xD6342C),
        ("RecordInk", 0xB52A23, 0xFF7A70),
        ("RecordTint", 0xFBE9E7, 0x4A2522),
        ("Accent", 0x2F6BD8, 0x5B8DEF),
        ("AccentTint", 0xEEF3FC, 0x243451),
        ("Good", 0x2E7D46, 0x5FC07F),
        ("GoodTint", 0xEAF4EC, 0x21382A),
        ("You", 0x2F5FB8, 0x7FA5EA),
        ("Them", 0x9A4A0B, 0xE8A15F),
        ("YouWave", 0x2F6BD8, 0x5B8DEF),
        ("ThemWave", 0xD9731F, 0xE8914A),
        ("Match", 0xFBE7A1, 0x5C4B17),
        ("CurrentMatch", 0xF6C453, 0x9A7316),
    ];

    private static readonly string[] FluentAccents =
    [
        "SystemAccentColor", "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3",
        "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3",
    ];

    private static readonly uint[] TagColors =
        [0x2F6BD8, 0xC2410C, 0xD9731F, 0x7C4DBA, 0x8A6D3B, 0x0F8B8D, 0x4B5563, 0x2E9E55, 0xDB2777];

    public static bool IsDark => Application.Current?.ActualThemeVariant == ThemeVariant.Dark;

    public static void Follow(Application application)
    {
        var palette = new ResourceDictionary();
        palette.ThemeDictionaries[ThemeVariant.Default] = Variant(dark: false);
        palette.ThemeDictionaries[ThemeVariant.Dark] = Variant(dark: true);
        application.Resources.MergedDictionaries.Add(palette);
    }

    public static IBrush Brush(string name) =>
        Application.Current is { } application
        && application.TryGetResource($"Palette.{name}", application.ActualThemeVariant, out var found)
        && found is IBrush brush
            ? brush
            : Brushes.Transparent;

    public static IBrush TagBrush(string tag)
    {
        var sum = 0;
        foreach (var rune in tag.ToLowerInvariant().EnumerateRunes()) sum = (sum * 31 + rune.Value) & 0xFFFF;
        return new ImmutableSolidColorBrush(FromHex(TagColors[sum % TagColors.Length]));
    }

    private static ResourceDictionary Variant(bool dark)
    {
        var resources = new ResourceDictionary();
        foreach (var (name, light, darker) in Colors)
        {
            var color = FromHex(dark ? darker : light);
            resources[$"Palette.{name}.Color"] = color;
            resources[$"Palette.{name}"] = new ImmutableSolidColorBrush(color);
            if (name != "Accent") continue;
            foreach (var fluent in FluentAccents) resources[fluent] = color;
        }
        return resources;
    }

    private static Color FromHex(uint hex) => Color.FromRgb((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
}
