using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DigisensusRecorder.App;

public partial class OnboardingWindow : Window
{
    private readonly OnboardingFlow flow;

    public OnboardingWindow(OnboardingFlow flow)
    {
        this.flow = flow;
        WalkthroughColors.Apply(Resources);
        DataContext = flow;
        InitializeComponent();
        TextDirection.Apply(this);
        flow.Permissions.StartWatching();
        Activated += (_, _) => flow.Permissions.Refresh();
    }

    public bool ShowsTray
    {
        get => Ready.ShowsTray;
        set => Ready.ShowsTray = value;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen) return;
        var area = screen.WorkingArea.Size.ToSize(screen.Scaling);
        MaxWidth = area.Width;
        MaxHeight = area.Height;
    }

    protected override void OnClosed(EventArgs e)
    {
        flow.Permissions.StopWatching();
        base.OnClosed(e);
    }

    private void Back(object? sender, RoutedEventArgs e) => flow.Back();

    private void Advance(object? sender, RoutedEventArgs e) => flow.Advance();
}
