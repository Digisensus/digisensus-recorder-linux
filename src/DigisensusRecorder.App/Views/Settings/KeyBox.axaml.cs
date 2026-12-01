using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace DigisensusRecorder.App;

public partial class KeyBox : UserControl
{
    public static readonly StyledProperty<string?> PasswordProperty =
        AvaloniaProperty.Register<KeyBox, string?>(nameof(Password), "", defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string?> PromptProperty =
        AvaloniaProperty.Register<KeyBox, string?>(nameof(Prompt), "");

    public KeyBox() => InitializeComponent();

    public string? Password
    {
        get => GetValue(PasswordProperty);
        set => SetValue(PasswordProperty, value);
    }

    public string? Prompt
    {
        get => GetValue(PromptProperty);
        set => SetValue(PromptProperty, value);
    }
}
