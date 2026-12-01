using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using DigisensusRecorder.App;

namespace DigisensusRecorder.Shots;

public sealed class ThemeSheet : UserControl
{
    private static readonly string[] Swatches =
    [
        "Canvas", "Sidebar", "Card", "Border", "Fill", "Track", "Ink", "Secondary", "Tertiary", "Strong", "OnStrong", "Record",
        "RecordInk", "RecordTint", "Accent", "AccentTint", "Good", "GoodTint", "You", "Them", "YouWave", "ThemWave", "Match", "CurrentMatch",
    ];

    private static readonly string[] TextClasses = ["Title", "Heading", "Secondary", "Tertiary", "Caption"];
    private static readonly string[] ButtonClasses = ["StrongButton", "AccentButton", "SoftButton", "PlainButton", "LinkButton"];
    private static readonly string[] Tags = ["pricing", "follow-up", "hiring", "legal", "roadmap"];

    public ThemeSheet()
    {
        var sheet = new StackPanel { Margin = new Thickness(24), Spacing = 18 };
        sheet.Children.Add(Row(Swatches.Select(Swatch)));
        sheet.Children.Add(Row(TextClasses.Select(name => Classed(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Bottom }, name))));
        sheet.Children.Add(Row(ButtonClasses.Select(name => Classed(new Button { Content = name }, name))
            .Append(Classed(new Button { Content = "Disabled", IsEnabled = false }, "SoftButton"))
            .Append(Classed(new Button { Content = Glyph.Settings }, "IconButton"))
            .Append(Classed(new Button { Content = Glyph.ChevronRight }, "DirectionalIconButton"))));
        sheet.Children.Add(Row(
        [
            Classed(new ToggleButton { Content = "Chip" }, "Chip"),
            Classed(new ToggleButton { Content = "Chip on", IsChecked = true }, "Chip"),
            Classed(new Border
            {
                Child = Row(
                [
                    Classed(new RadioButton { Content = "Segment", IsChecked = true }, "Segment"),
                    Classed(new RadioButton { Content = "Other" }, "Segment"),
                    Classed(new RadioButton { Content = "Small" }, "SmallSegment"),
                ], 0),
            }, "SegmentBar"),
            Classed(new CheckBox { Content = "Switch", Width = 110 }, "Switch"),
            Classed(new CheckBox { Content = "Switch on", IsChecked = true, Width = 130 }, "Switch"),
            Classed(new TextBox { PlaceholderText = "Field", Width = 140 }, "Field"),
            Classed(new TextBox { Text = "Field with text", Width = 140 }, "Field"),
            Classed(new TextBox { PlaceholderText = "PlainTextBox", Width = 120 }, "PlainTextBox"),
        ]));
        sheet.Children.Add(Row(
        [
            new ItemsControl
            {
                ItemsSource = Tags,
                ItemTemplate = Application.Current!.FindResource("TagChip") as IDataTemplate,
                ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel()),
            },
            Classed(new Avalonia.Controls.Shapes.Path(), "Sparkle"),
            Classed(new Border { Child = Classed(new TextBlock { Text = Glyph.Phone }, "Icon") }, "ChannelIcon"),
            Classed(new Border { Padding = new Thickness(14), Child = new TextBlock { Text = "Card" } }, "Card"),
            new ComboBox { ItemsSource = Tags, SelectedIndex = 0 },
            new Button { Content = "Default button" },
        ]));
        sheet.Children.Add(new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Children = { } });
        var glyphs = (WrapPanel)sheet.Children[^1];
        foreach (var glyph in typeof(Glyph).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Concat(typeof(WalkthroughGlyph).GetFields(BindingFlags.Public | BindingFlags.Static)))
        {
            glyphs.Children.Add(Named(glyph.Name, (string)glyph.GetRawConstantValue()!));
        }
        Content = new ScrollViewer { Content = sheet };
    }

    private static Control Named(string name, string glyph)
    {
        var cell = new StackPanel { Width = 86, Spacing = 4 };
        cell.Children.Add(Classed(new TextBlock { Text = glyph, FontSize = 20 }, "Icon"));
        cell.Children.Add(Classed(new TextBlock { Text = name, HorizontalAlignment = HorizontalAlignment.Center }, "Caption"));
        return cell;
    }

    private static Control Swatch(string name)
    {
        var cell = new StackPanel { Width = 78, Spacing = 4 };
        cell.Children.Add(new Border
        {
            Height = 30,
            CornerRadius = new CornerRadius(6),
            Background = Palette.Brush(name),
            BorderBrush = Palette.Brush("Border"),
            BorderThickness = new Thickness(1),
        });
        cell.Children.Add(Classed(new TextBlock { Text = name }, "Caption"));
        return cell;
    }

    private static WrapPanel Row(IEnumerable<Control> items, double spacing = 12)
    {
        var row = new WrapPanel { ItemSpacing = spacing, LineSpacing = spacing };
        foreach (var item in items)
        {
            if (item.VerticalAlignment == VerticalAlignment.Stretch) item.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(item);
        }
        return row;
    }

    private static T Classed<T>(T control, string name) where T : Control
    {
        control.Classes.Add(name);
        return control;
    }
}
