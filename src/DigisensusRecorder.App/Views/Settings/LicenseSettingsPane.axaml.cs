using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DigisensusRecorder.App;

public partial class LicenseSettingsPane : UserControl
{
    public LicenseSettingsPane() => InitializeComponent();

    private void ViewLicense(object? sender, RoutedEventArgs e)
    {
        if (DataContext is LicenseSettingsViewModel model && (sender as Control)?.DataContext is LicensedPackage package) model.View(package);
    }
}
