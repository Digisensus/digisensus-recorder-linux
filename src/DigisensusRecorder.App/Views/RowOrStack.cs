using Avalonia;
using Avalonia.Controls;

namespace DigisensusRecorder.App;

public sealed class RowOrStack : Panel
{
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<RowOrStack, double>(nameof(Spacing));

    public static readonly StyledProperty<double> NarrowestLeadProperty =
        AvaloniaProperty.Register<RowOrStack, double>(nameof(NarrowestLead));

    private bool isStacked;

    static RowOrStack() => AffectsMeasure<RowOrStack>(SpacingProperty, NarrowestLeadProperty);

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public double NarrowestLead
    {
        get => GetValue(NarrowestLeadProperty);
        set => SetValue(NarrowestLeadProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count != 2) return base.MeasureOverride(availableSize);
        var lead = Children[0];
        var trailer = Children[1];
        trailer.Measure(availableSize.WithHeight(double.PositiveInfinity));
        var besideTrailer = availableSize.Width - trailer.DesiredSize.Width - Spacing;
        isStacked = besideTrailer < NarrowestLead;
        lead.Measure(new Size(Math.Max(0, isStacked ? availableSize.Width : besideTrailer), double.PositiveInfinity));
        return isStacked
            ? new Size(Math.Max(lead.DesiredSize.Width, trailer.DesiredSize.Width), lead.DesiredSize.Height + Spacing + trailer.DesiredSize.Height)
            : new Size(lead.DesiredSize.Width + Spacing + trailer.DesiredSize.Width, Math.Max(lead.DesiredSize.Height, trailer.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count != 2) return base.ArrangeOverride(finalSize);
        var lead = Children[0];
        var trailer = Children[1];
        if (isStacked)
        {
            lead.Arrange(new Rect(0, 0, finalSize.Width, lead.DesiredSize.Height));
            trailer.Arrange(new Rect(0, lead.DesiredSize.Height + Spacing, Math.Min(finalSize.Width, trailer.DesiredSize.Width), trailer.DesiredSize.Height));
            return finalSize;
        }
        var trailerWidth = trailer.DesiredSize.Width;
        lead.Arrange(new Rect(0, 0, Math.Max(0, finalSize.Width - trailerWidth - Spacing), finalSize.Height));
        trailer.Arrange(new Rect(finalSize.Width - trailerWidth, 0, trailerWidth, finalSize.Height));
        return finalSize;
    }
}
