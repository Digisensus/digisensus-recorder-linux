using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace DigisensusRecorder.App;

public sealed class Highlighting
{
    public static readonly AttachedProperty<string?> SnippetProperty =
        AvaloniaProperty.RegisterAttached<Highlighting, TextBlock, string?>("Snippet");

    public static readonly AttachedProperty<string?> TextProperty =
        AvaloniaProperty.RegisterAttached<Highlighting, TextBlock, string?>("Text");

    public static readonly AttachedProperty<IReadOnlyList<TextHighlight>?> RangesProperty =
        AvaloniaProperty.RegisterAttached<Highlighting, TextBlock, IReadOnlyList<TextHighlight>?>("Ranges");

    static Highlighting()
    {
        SnippetProperty.Changed.AddClassHandler<TextBlock>(SnippetChanged);
        TextProperty.Changed.AddClassHandler<TextBlock>(RangesChanged);
        RangesProperty.Changed.AddClassHandler<TextBlock>(RangesChanged);
    }

    private Highlighting()
    {
    }

    public static string? GetSnippet(TextBlock target) => target.GetValue(SnippetProperty);

    public static void SetSnippet(TextBlock target, string? value) => target.SetValue(SnippetProperty, value);

    public static string? GetText(TextBlock target) => target.GetValue(TextProperty);

    public static void SetText(TextBlock target, string? value) => target.SetValue(TextProperty, value);

    public static IReadOnlyList<TextHighlight>? GetRanges(TextBlock target) => target.GetValue(RangesProperty);

    public static void SetRanges(TextBlock target, IReadOnlyList<TextHighlight>? value) => target.SetValue(RangesProperty, value);

    private static void SnippetChanged(TextBlock block, AvaloniaPropertyChangedEventArgs change)
    {
        var inlines = Emptied(block);
        var bold = false;
        foreach (var part in (change.NewValue as string ?? "").Split('«'))
        {
            var pieces = part.Split('»');
            for (var index = 0; index < pieces.Length; index++)
            {
                if (pieces[index].Length == 0) continue;
                var run = new Run(pieces[index]);
                if (bold && index == 0) run.FontWeight = FontWeight.Bold;
                inlines.Add(run);
            }
            bold = true;
        }
    }

    private static void RangesChanged(TextBlock block, AvaloniaPropertyChangedEventArgs change)
    {
        block.ActualThemeVariantChanged -= ThemeChanged;
        if (GetRanges(block) is { Count: > 0 }) block.ActualThemeVariantChanged += ThemeChanged;
        Paint(block);
    }

    private static void ThemeChanged(object? sender, EventArgs e)
    {
        if (sender is TextBlock block) Paint(block);
    }

    private static void Paint(TextBlock block)
    {
        var text = GetText(block) ?? "";
        var ranges = (GetRanges(block) ?? []).Where(range => range.Start >= 0 && range.Start + range.Length <= text.Length)
            .OrderBy(range => range.Start).ToList();
        var inlines = Emptied(block);
        var position = 0;
        foreach (var range in ranges)
        {
            if (range.Start < position) continue;
            if (range.Start > position) inlines.Add(new Run(text[position..range.Start]));
            inlines.Add(new Run(text.Substring(range.Start, range.Length))
            {
                Background = Palette.Brush(range.IsCurrent ? "CurrentMatch" : "Match"),
            });
            position = range.Start + range.Length;
        }
        if (position < text.Length) inlines.Add(new Run(text[position..]));
    }

    private static InlineCollection Emptied(TextBlock block)
    {
        var inlines = block.Inlines ??= [];
        inlines.Clear();
        return inlines;
    }
}
