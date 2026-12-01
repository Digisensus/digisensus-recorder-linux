using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class MainWindow : Window
{
    private readonly AppServices services;
    private readonly TrialPromptViewModel trialPrompt;
    private bool isOfferingLanguage;
    private bool showsTrialPrompt;
    private IInputElement? focusedBeforeTrialPrompt;
    private SettingsPage? settings;
    private PlayerModel? player;
    private CallDetailViewModel? played;
    private long? selected;

    public MainWindow(AppServices services)
    {
        this.services = services;
        Library = new LibraryViewModel(services.Library, services.Recorder, Dispatcher.UIThread);
        selected = Library.Selection;
        DataContext = Library;
        InitializeComponent();
        TextDirection.Apply(this);
        Pasteboard.Use(this);
        SidebarView.PermissionHost.Content = new PermissionStatus(services.Permissions);
        trialPrompt = new TrialPromptViewModel(Library, services.Settings, services.Shell, Dispatcher.UIThread);
        TrialPromptCard.DataContext = trialPrompt;
        Library.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(LibraryViewModel.TrialPrompt)) ShowTrialPrompt();
            if (change.PropertyName == nameof(LibraryViewModel.Detail)) HostPlayer();
            if (change.PropertyName == nameof(LibraryViewModel.Selection)) SelectionChanged();
        };
        services.Recorder.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(RecorderModel.IsRecording) && services.Recorder.IsRecording) HideSettings();
        };
        Library.WillTrash = Unload;
        HostPlayer();
        Bind(Key.R, KeyModifiers.Control, new Command(services.Recorder.Toggle, () => !showsTrialPrompt));
        Bind(Key.OemComma, KeyModifiers.Control, new Command(() => Library.OpenSettings(SettingsTab.General), () => !showsTrialPrompt));
        Bind(Key.F, KeyModifiers.Control, new Command(SearchTranscript));
        Bind(Key.G, KeyModifiers.Control, new Command(() => StepThroughMatches(1)));
        Bind(Key.G, KeyModifiers.Control | KeyModifiers.Shift, new Command(() => StepThroughMatches(-1)));
        Bind(Key.F3, KeyModifiers.None, new Command(() => StepThroughMatches(1)));
        Bind(Key.F3, KeyModifiers.Shift, new Command(() => StepThroughMatches(-1)));
        AddHandler(GotFocusEvent, KeepFocusInTrialPrompt, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, CancelTrialPrompt, RoutingStrategies.Tunnel);
        Activated += RefreshWhenActivated;
    }

    public LibraryViewModel Library { get; }

    public bool IsQuitting { get; set; }

    public bool StaysInBackground { get; set; }

    public bool IsPlaying => player?.IsPlaying == true;

    public bool IsOfferingLanguage
    {
        get => isOfferingLanguage;
        set
        {
            isOfferingLanguage = value;
            ShowTrialPrompt();
        }
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen) return;
        var area = screen.WorkingArea.Size.ToSize(screen.Scaling);
        Width = Math.Min(Width, area.Width);
        Height = Math.Min(Height, area.Height);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty) Appeared();
    }

    private void Bind(Key key, KeyModifiers modifiers, Command command) =>
        KeyBindings.Add(new KeyBinding { Gesture = new KeyGesture(key, modifiers), Command = command });

    private void Appeared()
    {
        if (IsVisible) _ = services.Account.LoadTrialOfferAsync();
        ShowTrialPrompt();
    }

    private void ShowTrialPrompt()
    {
        var prompt = Library.TrialPrompt;
        var shows = prompt is not null && IsVisible && !isOfferingLanguage;
        if (shows == showsTrialPrompt) return;
        showsTrialPrompt = shows;
        if (prompt is not null && shows)
        {
            focusedBeforeTrialPrompt = FocusManager?.GetFocusedElement();
            TrialPromptHost.IsVisible = true;
            trialPrompt.Appear(prompt);
            return;
        }
        trialPrompt.Disappear();
        TrialPromptHost.IsVisible = false;
        if (focusedBeforeTrialPrompt is InputElement { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } before) before.Focus();
        focusedBeforeTrialPrompt = null;
    }

    private bool IsInTrialPrompt(object? element) =>
        element is Visual visual && (ReferenceEquals(visual, TrialPromptHost) || TrialPromptHost.IsVisualAncestorOf(visual));

    private void KeepFocusInTrialPrompt(object? sender, FocusChangedEventArgs e)
    {
        if (!showsTrialPrompt || IsInTrialPrompt(e.Source)) return;
        Dispatcher.UIThread.Post(TrialPromptCard.FocusFirst, DispatcherPriority.Loaded);
    }

    private void CancelTrialPrompt(object? sender, KeyEventArgs e)
    {
        if (!showsTrialPrompt || e.Key != Key.Escape) return;
        trialPrompt.Cancel();
        e.Handled = true;
    }

    public void ShowSettings(SettingsTab tab)
    {
        if (settings is null)
        {
            settings = new SettingsPage(services);
            settings.AgentAccessHost.Content = new AgentAccessView { DataContext = services.Agents };
            settings.Closed += (_, _) => HideSettings();
            SettingsHost.Content = settings;
        }
        settings.Tab = tab;
        SettingsHostFrame.IsVisible = true;
    }

    public void HideSettings() => SettingsHostFrame.IsVisible = false;

    private void SelectionChanged()
    {
        if (Library.Selection == selected) return;
        selected = Library.Selection;
        if (selected is not null) HideSettings();
    }

    private bool ShowsTranscript =>
        !showsTrialPrompt && !SettingsHostFrame.IsVisible && DetailView.IsVisible && Library.Detail is { HasTranscript: true };

    private void SearchTranscript()
    {
        if (ShowsTranscript) DetailView.FocusTranscriptSearch();
    }

    private void StepThroughMatches(int by)
    {
        if (ShowsTranscript && Library.Detail is { IsSearchingTranscript: true } detail) detail.Step(by);
    }

    public void StopPlayer()
    {
        player?.Dispose();
        player = null;
    }

    private void HostPlayer()
    {
        if (played is not null) played.PropertyChanged -= DetailChanged;
        StopPlayer();
        played = Library.Detail;
        DetailView.Player.Content = null;
        if (played is not { } detail) return;

        var model = new PlayerModel(Dispatcher.UIThread, services.Log);
        player = model;
        DetailView.Player.Content = new PlayerView { DataContext = model };
        detail.PropertyChanged += DetailChanged;
        detail.PlayFrom = time =>
        {
            model.Seek(time);
            if (!model.IsPlaying) model.TogglePlayback();
        };
        model.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(PlayerModel.CurrentTime) or nameof(PlayerModel.IsPlaying))
            {
                detail.Playback(model.CurrentTime, model.IsPlaying);
            }
        };
        if (detail.IsPlayable) model.Load(detail.FilePath);
    }

    private void DetailChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName != nameof(CallDetailViewModel.IsPlayable) || played is not { } detail || player is not { } model) return;
        if (detail.IsPlayable) model.Load(detail.FilePath);
        else model.Unload();
    }

    private void Unload(Recording recording)
    {
        if (played?.Id == recording.Id) player?.Unload();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        Library.Detail?.Save();
        if (!IsQuitting && StaysInBackground)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }

    private void RefreshWhenActivated(object? sender, EventArgs e)
    {
        _ = services.Library.SyncFolderAsync();
        _ = services.Recorder.RefreshDevicesAsync();
    }
}
