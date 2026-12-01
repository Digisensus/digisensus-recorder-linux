using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class AISettingsPane : UserControl
{
    public AISettingsPane() => InitializeComponent();

    private AISettingsViewModel Model => (AISettingsViewModel)DataContext!;

    private void SendOnEnter(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Model.Account.Send.Execute(null);
        e.Handled = true;
    }

    private void ShareInviteLink(object? sender, RoutedEventArgs e) => ShareSheet.Show(AppPaths.AppName, Model.Account.InviteLink);

    private async void ConfirmDeletion(object? sender, RoutedEventArgs e)
    {
        var confirmed = await MessageBox.AskAsync(
            L.T("This removes your email address and signs out every device. Recordings on this PC are not affected."),
            L.T("Delete your Digisensus account?"),
            L.T("Delete Account"));
        if (confirmed) Model.Account.DeleteAccount();
    }
}
