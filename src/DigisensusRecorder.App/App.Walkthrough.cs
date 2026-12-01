using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Threading;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class RecorderApplication
{
    private OnboardingWindow? onboardingWindow;
    private OnboardingFlow? onboardingFlow;
    private bool relaunching;

    public static void Relaunch() => (Current as RecorderApplication)?.RelaunchNow();

    public void ShowOnboarding()
    {
        if (services is null) return;
        if (onboardingWindow is { } open)
        {
            open.Activate();
            return;
        }
        var flow = new OnboardingFlow(services, Relaunch, Dispatcher.UIThread);
        if (services.Settings.GetBool(OnboardingFlow.DoneKey)) flow.KeepCurrentSettings();
        flow.Finish = FinishOnboarding;
        var shown = new OnboardingWindow(flow) { ShowsTray = trayHost?.IsAvailable == true };
        shown.Closed += (_, _) =>
        {
            flow.Dispose();
            if (onboardingWindow != shown) return;
            onboardingWindow = null;
            onboardingFlow = null;
            LeaveOnboardingUnfinished();
        };
        onboardingFlow = flow;
        onboardingWindow = shown;
        shown.Show();
    }

    private void ShowFirstWindow(IReadOnlyList<string> arguments)
    {
        if (services is null || window is null) return;
        if (OnboardingFlow.IsDue(services.Settings))
        {
            ShowOnboarding();
            return;
        }
        if (AppLaunch.Has(arguments, AppLaunch.AfterUpdate))
        {
            RestoreWindowAfterUpdate();
            return;
        }
        if (StartsHidden(arguments)) return;
        var offersLanguage = LanguageOffer.IsDue(services.Settings, services.Language.Chosen);
        window.IsOfferingLanguage = offersLanguage;
        OpenMainWindow();
        if (offersLanguage) Dispatcher.UIThread.Post(() => _ = OfferLanguage());
    }

    private async Task OfferLanguage()
    {
        if (services is null || window is null) return;
        await new LanguageOfferWindow(services.Recorder, services.Language, Relaunch).ShowDialog(window);
        LanguageOffer.MarkMade(services.Settings);
        window.IsOfferingLanguage = false;
    }

    private void FinishOnboarding()
    {
        if (services is null || onboardingFlow is not { } flow) return;
        OnboardingSetup.Apply(flow, services.Recorder, services.Settings);
        var finished = onboardingWindow;
        onboardingWindow = null;
        onboardingFlow = null;
        finished?.Close();
        OpenMainWindow();
        PromptForFreeCalls();
    }

    private void LeaveOnboardingUnfinished()
    {
        if (services is null || window is null || window.IsVisible || window.IsQuitting || RunsWithoutWindows) return;
        if (services.Settings.GetBool(OnboardingFlow.DoneKey)) OpenMainWindow();
        else Quit();
    }

    private void RelaunchNow()
    {
        if (relaunching || LoginItem.ExecutablePath is not { Length: > 0 } path) return;
        relaunching = true;
        try
        {
            onlyCopy?.Dispose();
            onlyCopy = null;
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = false })?.Dispose();
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or ApplicationException or IOException)
        {
            relaunching = false;
            services?.Log.Write($"relaunch failed: {Core.Log.Describe(error)}");
            return;
        }
        Quit();
    }
}
