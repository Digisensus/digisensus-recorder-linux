using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class CallDetailView : UserControl
{
    private static readonly int[] Durations = [15, 30, 45, 60, 90, 120, 180];

    private CallDetailViewModel? shown;
    private Flyout? open;

    public CallDetailView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Show(DataContext as CallDetailViewModel);
        TranscriptScroller.AddHandler(PointerWheelChangedEvent, TranscriptScrolled, RoutingStrategies.Tunnel);
    }

    public ContentControl Player => PlayerHost;

    private CallDetailViewModel Detail => (CallDetailViewModel)DataContext!;

    private void Show(CallDetailViewModel? detail)
    {
        if (ReferenceEquals(shown, detail)) return;
        ClosePopup();
        if (shown is not null)
        {
            shown.PropertyChanged -= DetailChanged;
            shown.Tags.CollectionChanged -= TagsChanged;
            shown.ScrollToSegment -= ScrollTo;
        }
        shown = detail;
        if (detail is null) return;
        detail.PropertyChanged += DetailChanged;
        detail.Tags.CollectionChanged += TagsChanged;
        detail.ScrollToSegment += ScrollTo;
        RebuildMeta();
    }

    private void DetailChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName is nameof(CallDetailViewModel.When) or nameof(CallDetailViewModel.Duration)) RebuildMeta();
    }

    private void TagsChanged(object? sender, NotifyCollectionChangedEventArgs change) => RebuildMeta();

    private void RebuildMeta()
    {
        Meta.Children.Clear();
        if (shown is not { } detail) return;
        Meta.Children.Add(MetaText(detail.When));
        Meta.Children.Add(MetaText("·"));
        Meta.Children.Add(MetaText(detail.Duration));
        foreach (var tag in detail.Tags)
        {
            var chip = new ContentControl
            {
                Content = tag,
                ContentTemplate = Shared("TagChip"),
                Focusable = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 2, 0),
            };
            var menu = new ContextMenu();
            menu.Items.Add(RecordingMenu.Item(L.T("Remove “{0}”", tag), () => detail.RemoveTag(tag)));
            menu.Items.Add(RecordingMenu.Item(L.T("Show Calls Tagged “{0}”", tag), () => detail.Parent.ShowCallsTagged(tag)));
            chip.ContextMenu = menu;
            Meta.Children.Add(chip);
        }
        Meta.Children.Add(AddTagButton());
    }

    private static TextBlock MetaText(string text) => Tinted(new TextBlock
    {
        Text = text,
        FontSize = 13,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 8, 4),
    }, TextBlock.ForegroundProperty, "Secondary");

    private Button AddTagButton()
    {
        var outline = Tinted(new Rectangle
        {
            RadiusX = 11,
            RadiusY = 11,
            StrokeThickness = 1,
            StrokeDashArray = [3, 2],
            Opacity = 0.5,
        }, Shape.StrokeProperty, "Tertiary");
        var label = Tinted(new TextBlock
        {
            Text = L.T("+ Tag"),
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(8, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
        }, TextBlock.ForegroundProperty, "Secondary");
        var content = new Panel { Height = 22 };
        content.Children.Add(outline);
        content.Children.Add(label);
        var button = new Button
        {
            Theme = Themed("LinkButton"),
            Content = content,
            Margin = new Thickness(0, 0, 0, 4),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(button, L.T("Add tag"));
        AutomationProperties.SetName(button, L.T("Add tag"));
        button.Click += (_, _) => OfferTags(button);
        return button;
    }

    private void OfferTags(Control target)
    {
        var detail = Detail;
        detail.AddingTag = true;
        var field = Field(L.T("New or existing tag"));
        var suggestions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        void Fill()
        {
            suggestions.Children.Clear();
            foreach (var tag in detail.TagSuggestions)
            {
                var chip = new Button
                {
                    Theme = Themed("LinkButton"),
                    Content = tag,
                    ContentTemplate = Shared("TagChip"),
                };
                chip.Click += (_, _) => Add(tag);
                suggestions.Children.Add(chip);
            }
            suggestions.IsVisible = suggestions.Children.Count > 0;
        }
        void Add(string tag)
        {
            detail.AddTag(tag);
            ClosePopup();
        }
        field.TextChanged += (_, _) =>
        {
            detail.NewTag = field.Text ?? "";
            Fill();
        };
        field.KeyDown += (_, key) =>
        {
            if (key.Key == Key.Enter) Add(field.Text ?? "");
        };
        Fill();
        var panel = new StackPanel { Width = 236 };
        panel.Children.Add(field);
        panel.Children.Add(suggestions);
        OpenPopup(target, panel, field, PlacementMode.BottomEdgeAlignedLeft);
    }

    private void NameSpeaker(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: SegmentRowModel { SpeakerNumber: { } number } row } target) return;
        var detail = Detail;
        var field = Field(L.T("Speaker {0}", number + 1));
        AutomationProperties.SetName(field, L.T("Speaker’s name"));
        field.Text = row.SpeakerName;
        void Save()
        {
            detail.SetSpeakerName(number, field.Text ?? "");
            ClosePopup();
        }
        field.KeyDown += (_, key) =>
        {
            if (key.Key == Key.Enter) Save();
        };
        var panel = new StackPanel { Width = 252 };
        panel.Children.Add(new TextBlock { Text = L.T("Who is speaking?"), FontSize = 13, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 10) });
        panel.Children.Add(field);
        panel.Children.Add(Tinted(new TextBlock
        {
            Text = L.T("The name replaces the label wherever this person speaks in this call."),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 10),
        }, TextBlock.ForegroundProperty, "Secondary"));
        panel.Children.Add(Buttons(L.T("Save"), Save));
        OpenPopup(target, panel, field, PlacementMode.BottomEdgeAlignedLeft);
    }

    private void EditAgreement(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: AgreementRowModel row } target) return;
        if (Application.Current is not RecorderApplication application) return;
        var detail = Detail;
        var agreement = row.Agreement;
        var settings = application.Settings;
        var destinations = CalendarDestinationExtensions.AllCases.Where(destination => destination != CalendarDestination.ThisMac).ToList();
        var saved = CalendarDestinationExtensions.FromRawValue(settings.GetString(CalendarDestinationExtensions.StorageKey));
        var start = agreement.Start is { } instant ? LocalCalendar.Current.WallClock(instant) : DateTime.Now;

        var destination = new ComboBox { ItemsSource = destinations.Select(destination => destination.Title()).ToList(), HorizontalAlignment = HorizontalAlignment.Stretch };
        destination.SelectedIndex = Math.Max(0, destinations.IndexOf(saved ?? CalendarDestination.Google));
        var title = Field(L.T("Title"));
        title.Text = agreement.Title;
        var date = new CalendarDatePicker { SelectedDate = start.Date, HorizontalAlignment = HorizontalAlignment.Stretch };
        var time = Field("09:00");
        time.Text = agreement.IsAllDay ? "09:00" : start.ToString("HH:mm", CultureInfo.InvariantCulture);
        var allDay = new CheckBox { Content = L.T("All day"), IsChecked = agreement.IsAllDay };
        var wanted = agreement.DurationMinutes ?? Agreement.DefaultMinutes;
        var duration = new ComboBox
        {
            ItemsSource = Durations.Select(minutes => Recording.MinutesText(minutes * 60)).ToList(),
            SelectedIndex = Array.IndexOf(Durations, Durations.MinBy(minutes => Math.Abs(minutes - wanted))),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var explanation = Tinted(new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 10) },
            TextBlock.ForegroundProperty, "Tertiary");
        var timeRow = Labelled(L.T("Time"), time);
        var durationRow = Labelled(L.T("Duration"), duration);
        void Reflect()
        {
            var timed = allDay.IsChecked != true;
            timeRow.IsVisible = timed;
            durationRow.IsVisible = timed;
            explanation.Text = ExplanationOf(destinations[Math.Max(0, destination.SelectedIndex)]);
        }
        allDay.IsCheckedChanged += (_, _) => Reflect();
        destination.SelectionChanged += (_, _) => Reflect();
        Reflect();

        void Add()
        {
            var cleaned = (title.Text ?? "").Trim();
            if (cleaned.Length == 0) return;
            var day = date.SelectedDate ?? start.Date;
            var timed = allDay.IsChecked != true;
            var minutes = timed ? Agreement.MinutesIntoDay(time.Text ?? "") ?? 9 * 60 : 0;
            var chosen = destinations[Math.Max(0, destination.SelectedIndex)];
            settings.Set(CalendarDestinationExtensions.StorageKey, chosen.RawValue());
            detail.AddToCalendar(agreement with
            {
                Title = cleaned,
                Day = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Time = timed ? Agreement.TimeOf(minutes) : null,
                DurationMinutes = timed ? Durations[Math.Max(0, duration.SelectedIndex)] : null,
            }, chosen);
            ClosePopup();
        }

        var panel = new StackPanel { Width = 328 };
        panel.Children.Add(new TextBlock { Text = L.T("Add to Calendar"), FontSize = 14, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 0, 12) });
        panel.Children.Add(Labelled(L.T("Add to"), destination));
        panel.Children.Add(Labelled(L.T("Title"), title));
        panel.Children.Add(Labelled(L.T("Date"), date));
        panel.Children.Add(timeRow);
        panel.Children.Add(Labelled("", allDay));
        panel.Children.Add(durationRow);
        panel.Children.Add(explanation);
        panel.Children.Add(Buttons(L.T("Add"), Add));
        OpenPopup(target, panel, title, PlacementMode.BottomEdgeAlignedRight);
    }

    private static string ExplanationOf(CalendarDestination destination) => destination == CalendarDestination.OtherApp
        ? L.T("Opens the event in the app your computer uses for calendar files.")
        : destination.Explanation();

    private static Control Labelled(string label, Control control)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var text = Tinted(new TextBlock { Text = label, Width = 76, VerticalAlignment = VerticalAlignment.Center }, TextBlock.ForegroundProperty, "Secondary");
        DockPanel.SetDock(text, Dock.Left);
        row.Children.Add(text);
        row.Children.Add(control);
        return row;
    }

    private static TextBox Field(string prompt)
    {
        var field = new TextBox
        {
            Theme = Themed("Field"),
            PlaceholderText = prompt,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(field, prompt);
        return field;
    }

    private Control Buttons(string confirm, Action run)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Theme = Themed("SoftButton"), Content = L.T("Cancel"), Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => ClosePopup();
        var accept = new Button { Theme = Themed("AccentButton"), Content = confirm, Height = 30, Padding = new Thickness(16, 0, 16, 0), FontSize = 13 };
        accept.Click += (_, _) => run();
        row.Children.Add(cancel);
        row.Children.Add(accept);
        return row;
    }

    private void OpenPopup(Control target, Control content, Control? focus, PlacementMode placement)
    {
        ClosePopup();
        var popup = new Flyout
        {
            Content = content,
            Placement = placement,
            FlyoutPresenterTheme = this.FindResource("PopupCard") as ControlTheme,
        };
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(open, popup)) open = null;
            if (shown is not null) shown.AddingTag = false;
        };
        open = popup;
        popup.ShowAt(target);
        if (focus is not null) Dispatcher.UIThread.Post(() => focus.Focus(), DispatcherPriority.Loaded);
    }

    private void ClosePopup()
    {
        var popup = open;
        open = null;
        popup?.Hide();
    }

    private static T Tinted<T>(T control, AvaloniaProperty property, string tint) where T : Control
    {
        control[!property] = new DynamicResourceExtension($"Palette.{tint}");
        return control;
    }

    private static ControlTheme? Themed(string key) => Application.Current?.FindResource(key) as ControlTheme;

    private static IDataTemplate? Shared(string key) => Application.Current?.FindResource(key) as IDataTemplate;

    private void ScrollTo(int index, bool center)
    {
        if (shown is null || index < 0 || index >= shown.Segments.Count) return;
        Transcript.ScrollIntoView(index);
    }

    private void RunOffer(object? sender, RoutedEventArgs e) => Detail.RunOffer();

    private void Submit(object? sender, RoutedEventArgs e) => Detail.Parent.Submit(Detail.Recording);

    private void ShowMore(object? sender, RoutedEventArgs e) => OpenBelow(More, RecordingMenu.Build(Detail.Parent, Detail.Recording));

    private static void OpenBelow(Button button, ContextMenu menu)
    {
        menu.FontFamily = FontFamily.Default;
        menu.Placement = PlacementMode.BottomEdgeAlignedRight;
        menu.Open(button);
    }

    private void Reveal(object? sender, RoutedEventArgs e) => Detail.Parent.Reveal(Detail.Recording);

    private void TitleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Detail.Save();
        TopLevel.GetTopLevel(this)?.FocusManager?.Focus(null);
        e.Handled = true;
    }

    private void SaveNow(object? sender, RoutedEventArgs e) => (DataContext as CallDetailViewModel)?.Save();

    private void Redo(object? sender, RoutedEventArgs e) => Detail.Redo();

    private void CopyDecisions(object? sender, RoutedEventArgs e) => Detail.CopyDecisions();

    private void ShowSendMenu(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button) return;
        var detail = Detail;
        var menu = new ContextMenu();
        menu.Items.Add(RecordingMenu.Item(L.T("Copy as List"), detail.CopyActions));
        if (ShareSheet.IsOffered) menu.Items.Add(RecordingMenu.Item(L.T("Share…"), () => ShareSheet.Show(detail.ShareTitle, detail.ActionsList)));
        OpenBelow(button, menu);
    }

    private void PlayFromRow(object? sender, RoutedEventArgs e)
    {
        var seconds = (sender as Control)?.DataContext switch
        {
            DecisionRowModel decision => decision.AtSeconds,
            ActionRowModel action => action.AtSeconds,
            _ => null,
        };
        if (seconds is { } at) Detail.Play(at);
    }

    private void ToggleAction(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ActionRowModel action }) Detail.SetActionDone(action);
    }

    private void DismissAgreement(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: AgreementRowModel row }) Detail.Dismiss(row);
    }

    private void PlayAgreement(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: AgreementRowModel { Agreement.AtSeconds: { } at } }) Detail.Play(at);
    }

    private void PreviousMatch(object? sender, RoutedEventArgs e) => Detail.Step(-1);

    private void NextMatch(object? sender, RoutedEventArgs e) => Detail.Step(1);

    private void ClearQuery(object? sender, RoutedEventArgs e) => Detail.Query = "";

    public void FocusTranscriptSearch()
    {
        TranscriptSearchBox.Focus();
        TranscriptSearchBox.SelectAll();
    }

    private void QueryKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Detail.Step(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
        else if (e.Key == Key.Escape) Detail.Query = "";
    }

    private void TranscriptScrolled(object? sender, PointerWheelEventArgs e) => (DataContext as CallDetailViewModel)?.UserScrolled();

    private void SegmentClicked(object? sender, PointerPressedEventArgs e)
    {
        if (e.ClickCount != 2 || !e.GetCurrentPoint(null).Properties.IsLeftButtonPressed) return;
        if (sender is Control { DataContext: SegmentRowModel row }) Detail.Play(row.StartTime);
    }

    private void PlayFromSegment(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SegmentRowModel row }) Detail.Play(row.StartTime);
    }

    private void Follow(object? sender, RoutedEventArgs e) => Detail.Follow();
}
