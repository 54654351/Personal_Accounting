using Personal_Accounting.Models;
using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class AssetsPage : ContentPage
{
    private readonly AssetsPageModel _model;

    public AssetsPage(AssetsPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _model.LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert("加载失败", ex.Message, "好");
        }
    }

    private async void OnAccountTapped(object sender, TappedEventArgs e)
    {
        if (sender is TapGestureRecognizer { BindingContext: AccountListItem item })
            await _model.EditAccountAsync(item);
    }
}
