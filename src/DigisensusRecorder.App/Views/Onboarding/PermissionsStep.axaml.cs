using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DigisensusRecorder.App;

public partial class PermissionsStep : UserControl
{
    public PermissionsStep() => InitializeComponent();

    private void RunTest(object? sender, RoutedEventArgs e) => _ = (DataContext as OnboardingFlow)?.Recorder.RunAudioTestAsync();
}
