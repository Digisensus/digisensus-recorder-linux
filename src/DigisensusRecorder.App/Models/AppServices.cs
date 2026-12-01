using Avalonia.Threading;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed partial class AppServices : IDisposable
{
    public AppServices(Dispatcher dispatcher, JsonFileSettingsStore settings, LinuxMachine machine, AppLanguageSettings language)
    {
        PrivateFiles.CreateFolder(AppPaths.Data);
        Log = new FileLog(AppPaths.Log);
        Settings = settings;
        Machine = machine;
        Secrets = DesktopSecretStore.Open(AppPaths.Secrets, Log);
        var app = new LinuxAppInfo();
        Http = new AppHttp(userAgent: $"DigisensusRecorder/{app.Version} ({LinuxAppInfo.OperatingSystem})");
        App = app;
        var version = new AppVersion(app, Machine);
        var ai = new AISettings(Settings, Secrets);
        Version = version;
        Language = language;
        Messages = new MessageCenter(Http, new UsageStatistics(Settings, version, Machine, language), Settings, log: Log);
        Account = new DigisensusAccount(Http, version, Secrets, Settings, Machine, log: Log);
        Database = AppDatabase.OpenShared(AppPaths.Data, Log);
        Library = new LibraryStore(AppPaths.Recordings, Database, ai, Account, language, Settings, Http, version,
            new OpusRecordingAudio(), Shell, Shell, Log);
        Recorder = new RecorderModel(Library, Database.IsTemporary, Settings, Log, dispatcher);
        Agents = new AgentAccess(Recorder, Settings, Log, dispatcher);
        Updates = new LinuxUpdateController(app, version,
            new AppUpdates(Http, version, app.UpdatePublicKey, log: Log, platform: AppUpdates.Linux), Recorder, Library, Settings, Log, Shell,
            dispatcher, AppImageFile.Current, LinuxAppInfo.Architecture);
        Log.Write($"started {app.Version} ({app.Build}) on {Machine.OperatingSystem}");
    }

    public FileLog Log { get; }

    public JsonFileSettingsStore Settings { get; }

    public DesktopSecretStore Secrets { get; }

    public LinuxMachine Machine { get; }

    public LinuxShell Shell { get; } = new();

    public AppHttp Http { get; }

    public LinuxAppInfo App { get; }

    public AppVersion Version { get; }

    public AppLanguageSettings Language { get; }

    public MessageCenter Messages { get; }

    public DigisensusAccount Account { get; }

    public AppDatabase Database { get; }

    public LibraryStore Library { get; }

    public RecorderModel Recorder { get; }

    public AgentAccess Agents { get; }

    public async Task StartAsync()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.Recordings);
            var trial = Account.IsSignedIn ? Task.CompletedTask : Account.CheckTrialAsync();
            await Library.StartAsync();
            if (Account.IsSignedIn) await Account.RefreshAsync();
            await trial;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException)
        {
            Log.Write($"startup: {Core.Log.Describe(error)}");
        }
    }

    public void Dispose()
    {
        Agents.ShutDown();
        Recorder.Dispose();
        Library.Dispose();
        Database.Dispose();
        Http.Dispose();
        Secrets.Dispose();
    }
}
