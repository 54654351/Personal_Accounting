using Personal_Accounting.Models;
using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class AssetListPage : ContentPage
{
    private readonly AssetListPageModel _model;

    public AssetListPage(AssetListPageModel model)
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

    private async void OnAccountClicked(object sender, EventArgs e)
    {
        if (sender is Button { BindingContext: AccountListItem item })
            await _model.OpenAccountAsync(item);
    }
}
