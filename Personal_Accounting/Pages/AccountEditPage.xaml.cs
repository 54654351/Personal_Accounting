using Personal_Accounting.Models;
using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class AccountEditPage : ContentPage
{
    private readonly AccountEditPageModel _model;

    public AccountEditPage(AccountEditPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _model.InitializeAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert("提示", ex.Message, "好");
        }
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");

    private void OnKindTapped(object sender, TappedEventArgs e)
    {
        if (sender is TapGestureRecognizer { BindingContext: AccountKindOption option })
            _model.SelectKind(option.Kind);
    }

    private void OnIconTapped(object sender, TappedEventArgs e)
    {
        if (sender is TapGestureRecognizer { BindingContext: string icon })
            _model.SelectIcon(icon);
    }

    private void OnPayableTapped(object sender, TappedEventArgs e) => _model.SelectPayable(true);

    private void OnReceivableTapped(object sender, TappedEventArgs e) => _model.SelectPayable(false);
}
