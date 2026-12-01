using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace DigisensusRecorder.App;

public partial class OwnServiceSection : UserControl
{
    public OwnServiceSection() => InitializeComponent();

    private OwnServiceViewModel? Model => DataContext as OwnServiceViewModel;

    private void CommitServer(object? sender, RoutedEventArgs e) => Model?.CommitServer();

    private void CommitServerOnEnter(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Model?.CommitServer();
    }

    private void TestConnection(object? sender, RoutedEventArgs e) => Model?.TestConnection();
}
