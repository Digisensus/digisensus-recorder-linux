using System.Globalization;
using Avalonia;
using Avalonia.Threading;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class LinuxUpdateController : Observable, IUpdateController
{
    private const string AutomaticKey = "SUAutomaticallyUpdate";
    private const string BetasKey = "updateBetas";
    private const string LastCheckKey = "updateLastCheck";
    private const string StoreUpdates = "appstream://" + AppPaths.AppId;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(
        double.TryParse(Environment.GetEnvironmentVariable("DSREC_UPDATE_QUIET"), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            ? seconds : 10 * 60);

    private readonly AppUpdates updates;
    private readonly RecorderModel recorder;
    private readonly LibraryStore library;
    private readonly ISettingsStore settings;
    private readonly IAppLog log;
    private readonly ILinkOpener links;
    private readonly AppImageFile? image;
    private readonly string architecture;
    private readonly DispatcherTimer timer;
    private bool installsAutomatically;
    private bool includesBetas;
    private PendingUpdate? pending;
    private DateTimeOffset? lastCheck;
    private bool isChecking;
    private bool isOutdated;
    private (AppRelease Release, string Path)? downloaded;
    private DateTimeOffset lastBusy = DateTimeOffset.Now;

    public LinuxUpdateController(LinuxAppInfo app, AppVersion version, AppUpdates updates, RecorderModel recorder, LibraryStore library,
        ISettingsStore settings, IAppLog log, ILinkOpener links, Dispatcher dispatcher, AppImageFile? image, string architecture)
    {
        this.updates = updates;
        this.recorder = recorder;
        this.library = library;
        this.settings = settings;
        this.log = log;
        this.links = links;
        this.image = image;
        this.architecture = architecture;
        ComesFromStore = app.IsUpdatedFromOutside;
        HasStorePage = app.HasStorePage;
        IsEnabled = app.Distribution == LinuxAppInfo.LinuxDirect && updates.CanVerify && image is { CanBeReplaced: true };
        installsAutomatically = settings.GetOptionalBool(AutomaticKey) ?? true;
        includesBetas = settings.GetBool(BetasKey);
        lastCheck = settings.GetString(LastCheckKey) is { } text ? DateText.ParseInternet(text) : null;
        timer = new DispatcherTimer(TimeSpan.FromSeconds(30), DispatcherPriority.Background, dispatcher, (_, _) => Tick()) { IsEnabled = false };
        recorder.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(RecorderModel.IsRecording)) Changed(nameof(RestartWaitsForRecording));
        };
        version.UpdateRequired += () => dispatcher.Post(UpdateRequired);
        if (!IsEnabled) return;
        RemoveOldDownloads();
        timer.Start();
        dispatcher.Post(() => _ = CheckAsync(download: InstallsAutomatically), DispatcherPriority.ApplicationIdle);
    }

    public bool IsEnabled { get; }

    public bool ComesFromStore { get; }

    public bool HasStorePage { get; }

    public bool IsOutdated
    {
        get => isOutdated;
        private set => Set(ref isOutdated, value);
    }

    public bool InstallsAutomatically
    {
        get => installsAutomatically;
        set
        {
            if (!Set(ref installsAutomatically, value)) return;
            settings.Set(AutomaticKey, value);
            if (value && IsEnabled && pending is { IsReady: false }) _ = CheckAsync(download: true);
        }
    }

    public bool IncludesBetas
    {
        get => includesBetas;
        set
        {
            if (!Set(ref includesBetas, value)) return;
            settings.Set(BetasKey, value);
            if (IsEnabled) _ = CheckAsync(download: InstallsAutomatically);
        }
    }

    public PendingUpdate? Pending
    {
        get => pending;
        private set
        {
            if (Set(ref pending, value)) Changed(nameof(RestartWaitsForRecording));
        }
    }

    public DateTimeOffset? LastCheck
    {
        get => lastCheck;
        private set => Set(ref lastCheck, value);
    }

    public bool CanCheck => IsEnabled && !isChecking;

    public Func<bool>? AppInUse { get; set; }

    public bool RestartWaitsForRecording => recorder.IsRecording && Pending?.IsReady == true;

    public static string UpdatesFolder => Path.Combine(AppPaths.Data, "Updates");

    public void CheckNow()
    {
        if (ComesFromStore) OpenStore();
        else if (IsEnabled) _ = CheckAsync(download: true);
    }

    public void OpenStore()
    {
        if (HasStorePage) links.Open(StoreUpdates);
    }

    private void UpdateRequired()
    {
        IsOutdated = true;
        if (IsEnabled) _ = CheckAsync(download: InstallsAutomatically);
    }

    public void InstallNow()
    {
        if (RestartWaitsForRecording) return;
        if (downloaded is { } ready) Install(ready.Release, ready.Path);
        else CheckNow();
    }

    private bool IsQuiet
    {
        get
        {
            var busy = recorder.IsRecording || recorder.IsBusy || library.Transcribing.Count > 0 || library.Summarizing.Count > 0
                || AppInUse?.Invoke() == true;
            var now = DateTimeOffset.Now;
            if (busy) lastBusy = now;
            var lastActivity = recorder.LastCallSeen is { } seen && seen > lastBusy ? seen : lastBusy;
            return !busy && now - lastActivity > QuietPeriod;
        }
    }

    private void Tick()
    {
        var quiet = IsQuiet;
        if (downloaded is { } ready)
        {
            if (!InstallsAutomatically || !quiet) return;
            log.Write($"update: installing {Pending?.Version ?? "?"} now that the app is quiet");
            Install(ready.Release, ready.Path);
        }
        else if (!isChecking && DateTimeOffset.Now - (LastCheck ?? DateTimeOffset.MinValue) > CheckInterval)
        {
            _ = CheckAsync(download: InstallsAutomatically);
        }
    }

    private async Task CheckAsync(bool download)
    {
        if (isChecking) return;
        isChecking = true;
        Changed(nameof(CanCheck));
        try
        {
            var release = await updates.LatestAsync(IncludesBetas, architecture);
            LastCheck = DateTimeOffset.Now;
            settings.Set(LastCheckKey, DateText.InternetUTC(LastCheck.Value));
            if (release is not null && updates.IsNewer(release) && !release.IsBuiltFor(architecture))
            {
                log.Write($"update: {release.Version} is built for {release.Architecture ?? "an unnamed processor"}, not {architecture}, not offered");
                release = null;
            }
            if (release is null || !updates.IsNewer(release))
            {
                if (downloaded is null) Pending = null;
                return;
            }
            if (downloaded is null) Pending = new PendingUpdate(release.Version, IsReady: false);
            if (!download) return;
            var path = await updates.DownloadAsync(release, UpdatesFolder);
            if (AppImageFile.ProcessorOf(path) != architecture)
            {
                File.Delete(path);
                throw new UpdateRefused($"The downloaded update is not a program for {architecture}.");
            }
            downloaded = (release, path);
            Pending = new PendingUpdate(release.Version, IsReady: true);
            log.Write($"update: {release.Version} downloaded, waiting for a quiet moment");
        }
        catch (Exception error) when (error is HttpRequestException or UpdateRefused or IOException or UnauthorizedAccessException
            or OperationCanceledException)
        {
            log.Write($"update: {Core.Log.Describe(error)}");
        }
        finally
        {
            isChecking = false;
            Changed(nameof(CanCheck));
        }
    }

    private void Install(AppRelease release, string path)
    {
        downloaded = null;
        if (image is null || Application.Current is not RecorderApplication app) return;
        try
        {
            image.ReplaceWith(path, copy => updates.IsGenuine(release, copy));
            log.Write($"update: {Path.GetFileName(image.Path)} is now {release.Version} ({release.Build})");
            app.RememberWindowForUpdate();
            app.RestartAfterUpdate(image.Path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or UpdateRefused)
        {
            log.Write($"update: could not replace the AppImage: {error.Message}");
            Pending = Pending is { } waiting ? waiting with { IsReady = false } : null;
        }
    }

    private void RemoveOldDownloads()
    {
        image?.RemoveLeftovers();
        try
        {
            if (!Directory.Exists(UpdatesFolder)) return;
            foreach (var file in Directory.EnumerateFiles(UpdatesFolder)) File.Delete(file);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }
}
