using Avalonia;
using Avalonia.Controls;

namespace DigisensusRecorder.App;

public partial class ReadyStep : UserControl
{
    public static readonly StyledProperty<bool> ShowsTrayProperty = AvaloniaProperty.Register<ReadyStep, bool>(nameof(ShowsTray));

    public ReadyStep()
    {
        InitializeComponent();
        PlaceChoices();
    }

    public bool ShowsTray
    {
        get => GetValue(ShowsTrayProperty);
        set => SetValue(ShowsTrayProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShowsTrayProperty) PlaceChoices();
    }

    private void PlaceChoices() => Grid.SetColumnSpan(Choices, ShowsTray ? 1 : 3);
}
