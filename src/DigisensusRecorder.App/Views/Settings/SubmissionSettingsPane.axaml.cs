using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class SubmissionSettingsPane : UserControl
{
    public SubmissionSettingsPane()
    {
        InitializeComponent();
        VisibilityWatch.Of(this, _ => Model?.CommitEndpoint());
    }

    private SubmissionSettingsViewModel? Model => DataContext as SubmissionSettingsViewModel;

    private void CommitEndpoint(object? sender, RoutedEventArgs e) => Model?.CommitEndpoint();

    private void CommitEndpointOnEnter(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Model?.CommitEndpoint();
    }

    private void InsertCallTime(object? sender, RoutedEventArgs e) => Insert(SubmissionPayload.CallTimestamp);

    private void InsertAppName(object? sender, RoutedEventArgs e) => Insert(SubmissionPayload.AppName);

    private void Insert(string placeholder)
    {
        var end = Math.Min(Payload.SelectionStart, Payload.SelectionEnd) + placeholder.Length;
        Payload.SelectedText = placeholder;
        Payload.CaretIndex = end;
        Payload.Focus();
    }
}
