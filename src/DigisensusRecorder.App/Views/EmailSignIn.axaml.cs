using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public partial class EmailSignIn : UserControl
{
    public static readonly StyledProperty<bool> ShowsHeadingProperty =
        AvaloniaProperty.Register<EmailSignIn, bool>(nameof(ShowsHeading));

    public static readonly StyledProperty<bool> IsStackedProperty =
        AvaloniaProperty.Register<EmailSignIn, bool>(nameof(IsStacked));

    private const double Gap = 10;
    private const double InviteWidth = 170;

    private AccountViewModel? account;

    public EmailSignIn()
    {
        InitializeComponent();
        PlaceFields();
        DataContextChanged += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
        Loaded += (_, _) => Attach();
    }

    public bool ShowsHeading
    {
        get => GetValue(ShowsHeadingProperty);
        set => SetValue(ShowsHeadingProperty, value);
    }

    public bool IsStacked
    {
        get => GetValue(IsStackedProperty);
        set => SetValue(IsStackedProperty, value);
    }

    public bool FocusFirst()
    {
        if (account is null) return false;
        if (account.IsSigningIn) return Email.Focus();
        if (account.IsWaiting) return ResendButton.Focus();
        return false;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShowsHeadingProperty || change.Property == IsStackedProperty) PlaceFields();
    }

    private void PlaceFields()
    {
        Heading.IsVisible = ShowsHeading;
        Grid.SetColumnSpan(EmailField, IsStacked ? 3 : 1);
        Grid.SetRow(InviteField, IsStacked ? 1 : 0);
        Grid.SetColumn(InviteField, IsStacked ? 0 : 1);
        Grid.SetColumnSpan(InviteField, IsStacked ? 2 : 1);
        InviteField.Width = IsStacked ? double.NaN : InviteWidth;
        InviteField.Margin = IsStacked ? new Thickness(0, Gap, 0, 0) : new Thickness(Gap, 0, 0, 0);
        Grid.SetRow(SendButton, IsStacked ? 1 : 0);
        Grid.SetColumn(SendButton, 2);
        SendButton.Margin = IsStacked ? new Thickness(Gap, Gap, 0, 0) : new Thickness(Gap, 0, 0, 0);
    }

    private void Attach()
    {
        Detach();
        account = DataContext as AccountViewModel;
        if (account is null) return;
        account.PropertyChanged += AccountChanged;
        ShowTermsAcceptance();
    }

    private void Detach()
    {
        if (account is not null) account.PropertyChanged -= AccountChanged;
        account = null;
    }

    private void AccountChanged(object? sender, PropertyChangedEventArgs change) => ShowTermsAcceptance();

    private void ShowTermsAcceptance()
    {
        if (account is null) return;
        var text = account.HasInviteCode
            ? L.T("I accept the [Terms of Service]({0}) and the [Referral Program Terms]({1}).", account.TermsLink, account.ReferralTermsLink)
            : L.T("I accept the [Terms of Service]({0}).", account.TermsLink);
        if (text == (string?)TermsAcceptance.Tag) return;
        TermsAcceptance.Tag = text;
        LinkText.Show(TermsAcceptance, text, account.OpenLink);
        AutomationProperties.SetName(Accept, LinkText.Plain(text));
    }

    private void SendOnEnter(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        account?.Send.Execute(null);
        e.Handled = true;
    }
}
