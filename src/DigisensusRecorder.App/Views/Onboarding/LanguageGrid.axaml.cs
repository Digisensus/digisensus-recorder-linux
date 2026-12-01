using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DigisensusRecorder.App;

public partial class LanguageGrid : UserControl
{
    public LanguageGrid() => InitializeComponent();

    public event Action<string>? Chosen;

    private void Choose(object? sender, RoutedEventArgs e)
    {
        if ((sender as StyledElement)?.DataContext is LanguageChoice language) Chosen?.Invoke(language.Code);
    }
}
