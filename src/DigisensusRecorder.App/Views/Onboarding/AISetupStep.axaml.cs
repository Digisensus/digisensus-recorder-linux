using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DigisensusRecorder.App;

public partial class AISetupStep : UserControl
{
    public AISetupStep() => InitializeComponent();

    private void TestConnection(object? sender, RoutedEventArgs e) => (DataContext as OnboardingFlow)?.TestConnection();
}
