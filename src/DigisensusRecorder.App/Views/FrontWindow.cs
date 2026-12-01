using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace DigisensusRecorder.App;

public static class FrontWindow
{
    public static Window? Current
    {
        get
        {
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return null;
            var shown = desktop.Windows.Where(window => window.IsVisible).ToList();
            return shown.FirstOrDefault(window => window.IsActive) ?? shown.FirstOrDefault();
        }
    }
}
