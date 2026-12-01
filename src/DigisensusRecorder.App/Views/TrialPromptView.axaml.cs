using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace DigisensusRecorder.App;

public partial class TrialPromptView : UserControl
{
    private TrialPromptViewModel? model;
    private string? termsShown;

    public TrialPromptView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Attach();
    }

    public void FocusFirst()
    {
        if (model is not { IsOpen: true } || !IsEffectivelyVisible) return;
        var focused = model.Page switch
        {
            TrialPromptPage.Languages => LanguagesBack.Focus(),
            TrialPromptPage.SignIn => SignIn.FocusFirst() || SignInBack.Focus(),
            _ => (model.OffersTheCalls ? StartButton : SignInButton).Focus(),
        };
        if (!focused) FirstFocusable()?.Focus();
    }

    private InputElement? FirstFocusable() =>
        this.GetVisualDescendants().OfType<InputElement>()
            .FirstOrDefault(element => element is { Focusable: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true });

    private void Attach()
    {
        if (model is not null)
        {
            model.PropertyChanged -= ModelChanged;
            model.FocusWanted -= FocusLater;
        }
        model = DataContext as TrialPromptViewModel;
        if (model is null) return;
        model.PropertyChanged += ModelChanged;
        model.FocusWanted += FocusLater;
        ShowTerms();
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs change) => ShowTerms();

    private void FocusLater() => Dispatcher.UIThread.Post(FocusFirst, DispatcherPriority.Loaded);

    private void ShowTerms()
    {
        if (model is null) return;
        var text = model.TermsNotice;
        if (text == termsShown) return;
        termsShown = text;
        LinkText.Show(Terms, text, model.OpenLink);
    }

    private void Start(object? sender, RoutedEventArgs e) => model?.Start();

    private void ShowSignIn(object? sender, RoutedEventArgs e) => model?.ShowSignIn();

    private void ShowLanguages(object? sender, RoutedEventArgs e) => model?.ShowLanguages();

    private void Back(object? sender, RoutedEventArgs e) => model?.Back();

    private void Leave(object? sender, RoutedEventArgs e) => model?.Leave();
}
