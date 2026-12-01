using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.VisualTree;

namespace DigisensusRecorder.App;

public static partial class LinkText
{
    public static void Show(TextBlock block, string markdown, Action<string> open)
    {
        var inlines = block.Inlines ??= [];
        inlines.Clear();
        var position = 0;
        foreach (Match link in Link().Matches(markdown))
        {
            if (link.Index > position) inlines.Add(new Run(markdown[position..link.Index]));
            var address = link.Groups[2].Value;
            var button = new InlineLink { Content = link.Groups[1].Value };
            button.Click += (_, _) => open(address);
            inlines.Add(new InlineUIContainer(button));
            position = link.Index + link.Length;
        }
        if (position < markdown.Length) inlines.Add(new Run(markdown[position..]));
    }

    public static string Plain(string markdown) => Link().Replace(markdown, "$1");

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)]+)\)")]
    private static partial Regex Link();
}

public sealed class InlineLink : Button
{
    public InlineLink() => Classes.Add("LinkButton");

    protected override Type StyleKeyOverride => typeof(Button);

    protected override Size MeasureOverride(Size availableSize)
    {
        var measured = base.MeasureOverride(availableSize);
        if (this.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault() is { } label)
        {
            var baseline = label.TextLayout.Baseline;
            if (TextBlock.GetBaselineOffset(this) != baseline) TextBlock.SetBaselineOffset(this, baseline);
        }
        return measured;
    }
}
