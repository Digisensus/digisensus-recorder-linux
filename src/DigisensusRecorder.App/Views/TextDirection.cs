using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class TextDirection
{
    public static readonly AttachedProperty<string?> FollowsProperty =
        AvaloniaProperty.RegisterAttached<TextDirection, Control, string?>("Follows");

    static TextDirection() => FollowsProperty.Changed.AddClassHandler<Control>(FollowsChanged);

    private TextDirection()
    {
    }

    public static FlowDirection Interface { get; private set; } = FlowDirection.LeftToRight;

    public static bool IsRightToLeft => Interface == FlowDirection.RightToLeft;

    public static void Use(string language) =>
        Interface = AppLanguage.IsRightToLeft(language) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    public static void Apply(Window window) => window.FlowDirection = Interface;

    public static string? GetFollows(Control target) => target.GetValue(FollowsProperty);

    public static void SetFollows(Control target, string? value) => target.SetValue(FollowsProperty, value);

    private static void FollowsChanged(Control element, AvaloniaPropertyChangedEventArgs change)
    {
        var direction = AppLanguage.StartsRightToLeft(change.NewValue as string ?? "") switch
        {
            true => FlowDirection.RightToLeft,
            false => FlowDirection.LeftToRight,
            null => Interface,
        };
        var alignment = IsRightToLeft ? TextAlignment.Right : TextAlignment.Left;
        element.FlowDirection = direction;
        if (element is TextBlock block) block.TextAlignment = alignment;
        if (element is TextBox box) box.TextAlignment = alignment;
    }
}
