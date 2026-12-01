using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace DigisensusRecorder.App;

public sealed class DividedStack : StackPanel
{
    public static readonly StyledProperty<IBrush?> DividerBrushProperty =
        AvaloniaProperty.Register<DividedStack, IBrush?>(nameof(DividerBrush));

    private readonly Dividers dividers = new();

    public DividedStack() => VisualChildren.Add(dividers);

    public IBrush? DividerBrush
    {
        get => GetValue(DividerBrushProperty);
        set => SetValue(DividerBrushProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DividerBrushProperty) dividers.Show(DividerBrush);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var arranged = base.ArrangeOverride(finalSize);
        var offsets = new List<double>();
        var offset = 0.0;
        var anyAbove = false;
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            if (anyAbove) offsets.Add(Math.Round(offset));
            anyAbove = true;
            offset += child.DesiredSize.Height;
        }
        dividers.Show(offsets);
        dividers.Arrange(new Rect(arranged));
        return arranged;
    }

    private sealed class Dividers : Control
    {
        private IReadOnlyList<double> offsets = [];
        private IBrush? brush;

        public Dividers() => IsHitTestVisible = false;

        public void Show(IBrush? chosen)
        {
            brush = chosen;
            InvalidateVisual();
        }

        public void Show(IReadOnlyList<double> found)
        {
            if (found.SequenceEqual(offsets)) return;
            offsets = found;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            if (brush is null) return;
            foreach (var offset in offsets) context.FillRectangle(brush, new Rect(0, offset, Bounds.Width, 1));
        }
    }
}

public sealed class SettingsRow : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<SettingsRow, string?>(nameof(Title), "");

    public static readonly StyledProperty<string?> DetailProperty =
        AvaloniaProperty.Register<SettingsRow, string?>(nameof(Detail), "");

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Detail
    {
        get => GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }
}

public sealed class CreditAmount : Control
{
    public static readonly StyledProperty<double> AmountProperty =
        AvaloniaProperty.Register<CreditAmount, double>(nameof(Amount));

    public static readonly StyledProperty<double> FontSizeProperty = TextElement.FontSizeProperty.AddOwner<CreditAmount>();

    public static readonly StyledProperty<FontWeight> FontWeightProperty = TextElement.FontWeightProperty.AddOwner<CreditAmount>();

    public static readonly StyledProperty<FontFamily> FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner<CreditAmount>();

    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<CreditAmount>();

    private const double Gap = 2;

    static CreditAmount()
    {
        AffectsMeasure<CreditAmount>(AmountProperty, FontSizeProperty, FontWeightProperty, FontFamilyProperty);
        AffectsRender<CreditAmount>(AmountProperty, FontSizeProperty, FontWeightProperty, FontFamilyProperty, ForegroundProperty);
    }

    public double Amount
    {
        get => GetValue(AmountProperty);
        set => SetValue(AmountProperty, value);
    }

    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public FontWeight FontWeight
    {
        get => GetValue(FontWeightProperty);
        set => SetValue(FontWeightProperty, value);
    }

    public FontFamily FontFamily
    {
        get => GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override bool BypassFlowDirectionPolicies => true;

    protected override Size MeasureOverride(Size availableSize)
    {
        var number = Text(Amount.ToString("N2", CultureInfo.CurrentCulture), FontWeight);
        var symbol = Text("D", FontWeight.SemiBold);
        return new Size(number.WidthIncludingTrailingWhitespace + Gap + symbol.Width, Math.Max(number.Height, symbol.Height));
    }

    public override void Render(DrawingContext context)
    {
        if (Foreground is not { } ink) return;
        var number = Text(Amount.ToString("N2", CultureInfo.CurrentCulture), FontWeight);
        var symbol = Text("D", FontWeight.SemiBold);
        context.DrawText(number, new Point(0, 0));
        var left = number.WidthIncludingTrailingWhitespace + Gap;
        context.DrawText(symbol, new Point(left, 0));
        var capTop = symbol.Baseline - symbol.Extent;
        var capHeight = symbol.Extent;
        var stroke = Math.Max(1, FontSize * 0.09);
        var reach = capHeight * 0.24;
        foreach (var across in new[] { 0.34, 0.56 })
        {
            var x = left + symbol.Width * across - stroke / 2;
            context.FillRectangle(ink, new Rect(x, capTop - reach * 0.6, stroke, reach));
            context.FillRectangle(ink, new Rect(x, capTop + capHeight - reach * 0.4, stroke, reach));
        }
    }

    private FormattedText Text(string text, FontWeight weight) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(FontFamily, FontStyle.Normal, weight), FontSize, Foreground);
}

public sealed class CreditBar : Control
{
    public static readonly StyledProperty<double> FractionProperty =
        AvaloniaProperty.Register<CreditBar, double>(nameof(Fraction));

    public static readonly StyledProperty<IBrush?> TrackProperty =
        AvaloniaProperty.Register<CreditBar, IBrush?>(nameof(Track), Brushes.LightGray);

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<CreditBar, IBrush?>(nameof(Fill), Brushes.Gray);

    static CreditBar() => AffectsRender<CreditBar>(FractionProperty, TrackProperty, FillProperty);

    public double Fraction
    {
        get => GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    public IBrush? Track
    {
        get => GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        var radius = height / 2;
        context.DrawRectangle(Track, null, new Rect(0, 0, width, height), radius, radius);
        var filled = width * Math.Clamp(Fraction, 0, 1);
        if (filled >= height) context.DrawRectangle(Fill, null, new Rect(0, 0, filled, height), radius, radius);
    }
}

public sealed class IsValue : IValueConverter
{
    public static bool Matches(object? value, object? wanted) =>
        Equals(value, wanted) || (wanted is string text && System.Convert.ToString(value, CultureInfo.InvariantCulture) == text);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Matches(value, parameter);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? parameter : BindingOperations.DoNothing;
}

public sealed class ShownIfValue : IValueConverter
{
    public bool Inverted { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        IsValue.Matches(value, parameter) != Inverted;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}
