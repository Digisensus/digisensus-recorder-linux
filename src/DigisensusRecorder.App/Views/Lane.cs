using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using DigisensusRecorder.Audio;

namespace DigisensusRecorder.App;

public sealed class Lane : Control
{
    private const double Step = 5;
    private const double BarWidth = 3;
    private const double UnplayedOpacity = 0.45;
    private const double EmptyOpacity = 0.25;

    public static readonly StyledProperty<IReadOnlyList<float>?> PeaksProperty =
        AvaloniaProperty.Register<Lane, IReadOnlyList<float>?>(nameof(Peaks));

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<Lane, double>(nameof(Progress));

    public static readonly StyledProperty<IBrush> FillProperty =
        AvaloniaProperty.Register<Lane, IBrush>(nameof(Fill), Brushes.Gray);

    private int drawnPlayedBars = -1;

    static Lane()
    {
        AffectsRender<Lane>(PeaksProperty, FillProperty);
        ProgressProperty.Changed.AddClassHandler<Lane>((lane, _) => lane.ProgressChanged());
    }

    public event Action<double>? SeekRequested;

    public IReadOnlyList<float>? Peaks
    {
        get => GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public IBrush Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public string PositionText { get; set; } = "";

    private static int BarCount(double width) => Math.Max(1, (int)(width / Step));

    public override void Render(DrawingContext drawing)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        drawing.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

        var peaks = Peaks;
        var bars = BarCount(width);
        var played = Waveform.PlayedBars(bars, Progress);
        drawnPlayedBars = played;
        if (peaks is null || peaks.Count == 0)
        {
            using (drawing.PushOpacity(EmptyOpacity)) drawing.DrawRectangle(Fill, null, new Rect(0, height / 2 - 1, width, 2));
            return;
        }

        DrawBars(drawing, peaks, bars, 0, played, height);
        using (drawing.PushOpacity(UnplayedOpacity)) DrawBars(drawing, peaks, bars, played, bars, height);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        e.Pointer.Capture(this);
        RequestSeek(e);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (ReferenceEquals(e.Pointer.Captured, this)) RequestSeek(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (ReferenceEquals(e.Pointer.Captured, this)) e.Pointer.Capture(null);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private void DrawBars(DrawingContext drawing, IReadOnlyList<float> peaks, int bars, int from, int to, double height)
    {
        for (var bar = from; bar < to; bar++)
        {
            var barHeight = Waveform.BarHeight(Waveform.BarPeak(peaks, bar, bars), height);
            drawing.DrawRectangle(Fill, null, new Rect(bar * Step, (height - barHeight) / 2, BarWidth, barHeight), 1.5, 1.5);
        }
    }

    private void RequestSeek(PointerEventArgs e)
    {
        if (Bounds.Width <= 0) return;
        SeekRequested?.Invoke(Math.Clamp(e.GetPosition(this).X / Bounds.Width, 0, 1));
    }

    private void ProgressChanged()
    {
        if (Waveform.PlayedBars(BarCount(Bounds.Width), Progress) != drawnPlayedBars) InvalidateVisual();
    }

    private sealed class Peer(Lane lane) : ControlAutomationPeer(lane), IValueProvider
    {
        public bool IsReadOnly => true;

        public string? Value => lane.PositionText;

        public void SetValue(string? value)
        {
        }
    }
}
