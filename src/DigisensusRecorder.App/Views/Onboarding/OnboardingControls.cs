using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

namespace DigisensusRecorder.App;

public sealed class FlowLayout : Panel
{
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<FlowLayout, double>(nameof(Spacing), 6.0);

    public static readonly StyledProperty<bool> IsCenteredProperty = AvaloniaProperty.Register<FlowLayout, bool>(nameof(IsCentered));

    static FlowLayout()
    {
        AffectsMeasure<FlowLayout>(SpacingProperty);
        AffectsArrange<FlowLayout>(IsCenteredProperty);
    }

    private sealed class Row
    {
        public List<Control> Items { get; } = [];

        public double Width { get; set; }

        public double Height { get; set; }
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public bool IsCentered
    {
        get => GetValue(IsCenteredProperty);
        set => SetValue(IsCenteredProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children) child.Measure(Size.Infinity);
        var rows = Rows(availableSize.Width);
        var width = rows.Count == 0 ? 0 : rows.Max(row => row.Width);
        var height = rows.Sum(row => row.Height) + Spacing * Math.Max(0, rows.Count - 1);
        return new Size(double.IsInfinity(availableSize.Width) ? width : Math.Min(width, availableSize.Width), height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var y = 0.0;
        foreach (var row in Rows(finalSize.Width))
        {
            var x = IsCentered ? Math.Max(0, (finalSize.Width - row.Width) / 2) : 0;
            foreach (var item in row.Items)
            {
                var size = item.DesiredSize;
                item.Arrange(new Rect(x, y + (row.Height - size.Height) / 2, size.Width, size.Height));
                x += size.Width + Spacing;
            }
            y += row.Height + Spacing;
        }
        return finalSize;
    }

    private List<Row> Rows(double width)
    {
        var rows = new List<Row> { new() };
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            var size = child.DesiredSize;
            var row = rows[^1];
            if (row.Items.Count > 0 && row.Width + Spacing + size.Width > width)
            {
                row = new Row();
                rows.Add(row);
            }
            row.Width += row.Items.Count == 0 ? size.Width : Spacing + size.Width;
            row.Items.Add(child);
            row.Height = Math.Max(row.Height, size.Height);
        }
        return [.. rows.Where(row => row.Items.Count > 0)];
    }
}

public static class WalkthroughColors
{
    private static readonly (string Name, uint Light, uint Dark)[] Colors =
    [
        ("Walkthrough.Record", 0xC02E26, 0xFF7A70),
        ("Walkthrough.Orange", 0xB25E14, 0xF0A35E),
        ("Walkthrough.OrangeTint", 0xFDF1E6, 0x45331F),
        ("Walkthrough.Blue", 0x1F5E86, 0x7DB8E0),
        ("Walkthrough.BlueTint", 0xE6F2F9, 0x1F3542),
    ];

    public static void Apply(IResourceDictionary resources)
    {
        var colors = new ResourceDictionary();
        colors.ThemeDictionaries[ThemeVariant.Light] = Variant(dark: false);
        colors.ThemeDictionaries[ThemeVariant.Dark] = Variant(dark: true);
        resources.MergedDictionaries.Add(colors);
    }

    private static ResourceDictionary Variant(bool dark)
    {
        var resources = new ResourceDictionary();
        foreach (var (name, light, darker) in Colors)
        {
            var hex = dark ? darker : light;
            resources[name] = new ImmutableSolidColorBrush(Color.FromRgb((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex));
        }
        return resources;
    }
}
