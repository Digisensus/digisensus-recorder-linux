using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace DigisensusRecorder.App;

public partial class SettingsPage : UserControl
{
    private readonly SettingsViewModel model;

    public SettingsPage(AppServices services)
    {
        model = new SettingsViewModel(services, RecorderApplication.Relaunch, Dispatcher.UIThread);
        DataContext = model;
        InitializeComponent();
        VisibilityWatch.Of(this, visible =>
        {
            model.IsShown = visible;
            DoneButton.IsCancel = visible;
        });
    }

    public event EventHandler? Closed;

    public SettingsTab Tab
    {
        get => model.Tab;
        set => model.Tab = value;
    }

    public ContentControl AgentAccessHost => AdvancedPane.AgentAccessHost;

    private void Done(object? sender, RoutedEventArgs e) => Closed?.Invoke(this, EventArgs.Empty);
}
