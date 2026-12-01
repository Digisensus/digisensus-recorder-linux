using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace DigisensusRecorder.App;

public sealed class LevelBars : Control
{
    public static readonly StyledProperty<IEnumerable<float>?> LevelsProperty =
        AvaloniaProperty.Register<LevelBars, IEnumerable<float>?>(nameof(Levels));

    public static readonly StyledProperty<IBrush> FillProperty =
        AvaloniaProperty.Register<LevelBars, IBrush>(nameof(Fill), Brushes.Gray);

    public static readonly StyledProperty<bool> FadeProperty =
        AvaloniaProperty.Register<LevelBars, bool>(nameof(Fade), true);

    public static readonly StyledProperty<double> MaxBarHeightProperty =
        AvaloniaProperty.Register<LevelBars, double>(nameof(MaxBarHeight), 32.0);

    private INotifyCollectionChanged? followed;

    static LevelBars() => AffectsRender<LevelBars>(LevelsProperty, FillProperty, FadeProperty, MaxBarHeightProperty);

    public IEnumerable<float>? Levels
    {
        get => GetValue(LevelsProperty);
        set => SetValue(LevelsProperty, value);
    }

    public IBrush Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public bool Fade
    {
        get => GetValue(FadeProperty);
        set => SetValue(FadeProperty, value);
    }

    public double MaxBarHeight
    {
        get => GetValue(MaxBarHeightProperty);
        set => SetValue(MaxBarHeightProperty, value);
    }

    public static float Loudness(float level) =>
        level > 0 ? MathF.Min(1, MathF.Max(0, (20 * MathF.Log10(level) + 50) / 50)) : 0;

    public override void Render(DrawingContext drawing)
    {
        const double step = 5;
        var width = Bounds.Width;
        var height = Bounds.Height;
        var count = Math.Min(RecorderModel.HistoryLength, (int)(width / step));
        var all = Levels?.ToList() ?? [];
        var shown = all.Skip(Math.Max(0, all.Count - count)).ToList();
        var start = width - shown.Count * step;
        for (var offset = 0; offset < shown.Count; offset++)
        {
            var bar = Math.Max(2, Loudness(shown[offset]) * Math.Min(MaxBarHeight, height));
            var age = offset / (double)Math.Max(1, count - 1);
            using (drawing.PushOpacity(Fade ? 0.25 + 0.75 * age : 1))
            {
                drawing.DrawRectangle(Fill, null, new Rect(start + offset * step, (height - bar) / 2, 3, bar), 1.5, 1.5);
            }
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LevelsProperty) Follow();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Follow();
    }

    private void Follow()
    {
        if (followed is not null) followed.CollectionChanged -= Redraw;
        followed = this.IsAttachedToVisualTree() ? Levels as INotifyCollectionChanged : null;
        if (followed is not null) followed.CollectionChanged += Redraw;
        InvalidateVisual();
    }

    private void Redraw(object? sender, NotifyCollectionChangedEventArgs change) => InvalidateVisual();
}
