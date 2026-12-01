using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class RecorderApplication
{
    private static readonly TimeSpan LongestPauseWhileInUse = TimeSpan.FromMinutes(2);

    public void RestartAfterUpdate(string program)
    {
        string[] arguments = window is { IsVisible: true } ? [AppLaunch.AfterUpdate] : [AppLaunch.AfterUpdate, AppLaunch.Hidden];
        AfterExit.Start(program, arguments);
        QuitForUpdate();
    }

    private void KeepInstallationCurrent()
    {
        if (services is null) return;
        foreach (var failure in DesktopIntegration.Current?.Refresh() ?? []) services.Log.Write($"desktop integration: {failure}");
        UserActivity.Watch();
        if (services.Updates is LinuxUpdateController updates) updates.AppInUse = IsInUse;
    }

    private bool IsInUse() =>
        window is { } main && (main.IsPlaying
            || (desktop?.Windows.Any(open => open.IsActive) == true && UserActivity.Idle < LongestPauseWhileInUse));
}
