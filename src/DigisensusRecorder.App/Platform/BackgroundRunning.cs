namespace DigisensusRecorder.App;

public enum ClosedWindow
{
    QuitsTheApp,
    Hides,
    Minimizes,
}

public static class BackgroundRunning
{
    public static bool IsWanted(bool hasTray, bool startedHidden, bool opensAtLogin) => hasTray || startedHidden || opensAtLogin;

    public static ClosedWindow WhenClosed(bool runsInBackground, bool isRecording) =>
        runsInBackground ? ClosedWindow.Hides : isRecording ? ClosedWindow.Minimizes : ClosedWindow.QuitsTheApp;
}
