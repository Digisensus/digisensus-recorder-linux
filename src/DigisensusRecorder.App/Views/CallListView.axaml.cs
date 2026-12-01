using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace DigisensusRecorder.App;

public partial class CallListView : UserControl
{
    private LibraryViewModel? watched;

    public CallListView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch();
        Scroller.AddHandler(KeyDownEvent, ListKeyDown, RoutingStrategies.Tunnel);
    }

    private LibraryViewModel Library => (LibraryViewModel)DataContext!;

    private void Watch()
    {
        if (watched is not null) watched.PropertyChanged -= SelectionChanged;
        watched = DataContext as LibraryViewModel;
        if (watched is not null) watched.PropertyChanged += SelectionChanged;
    }

    private void SelectionChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName != nameof(LibraryViewModel.Selection) || watched?.Selection is not { } id) return;
        Dispatcher.UIThread.Post(() =>
        {
            var row = watched.Rows.OfType<CallRowModel>().FirstOrDefault(listed => listed.Id == id);
            if (row is not null && RowList.ContainerFromItem(row) is { } shown) shown.BringIntoView();
        });
    }

    private void ChooseCall(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is CallRowModel row) Library.Choose(row);
        Scroller.Focus();
    }

    private void OpenRowMenu(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not CallRowModel row) return;
        var menu = RecordingMenu.Build(Library, row.Recording);
        menu.FlowDirection = TextDirection.Interface;
        menu.Open(button);
        e.Handled = true;
    }

    private void ShowLive(object? sender, RoutedEventArgs e) => Library.ShowLive();

    private void ClearSearch(object? sender, RoutedEventArgs e)
    {
        Library.SearchText = "";
        Search.Focus();
    }

    private void ListKeyDown(object? sender, KeyEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox) return;
        switch (e.Key)
        {
            case Key.Down:
                Library.Move(1);
                e.Handled = true;
                break;
            case Key.Up:
                Library.Move(-1);
                e.Handled = true;
                break;
            case Key.Delete:
                Library.DeleteSelected();
                e.Handled = true;
                break;
        }
    }
}
