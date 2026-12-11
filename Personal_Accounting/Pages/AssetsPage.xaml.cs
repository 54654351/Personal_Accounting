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

    private async void OnAccountClicked(object sender, EventArgs e)
    {
        if (_model.IsSortMode) return;
        if (sender is Button { BindingContext: AccountListItem item })
            await _model.EditAccountAsync(item);
    }

    private async void OnMoveAccountUp(object sender, EventArgs e)
    {
        if (sender is Button { BindingContext: AccountListItem item })
            await _model.MoveAccountUpAsync(item);
    }

    private async void OnMoveAccountDown(object sender, EventArgs e)
    {
        if (sender is Button { BindingContext: AccountListItem item })
            await _model.MoveAccountDownAsync(item);
    }

    private async void OnMoveGroupUp(object sender, EventArgs e)
    {
        if (sender is Button { BindingContext: AccountGroupView group })
            await _model.MoveGroupUpAsync(group);
    }

    private async void OnMoveGroupDown(object sender, EventArgs e)
    {
        if (sender is Button { BindingContext: AccountGroupView group })
            await _model.MoveGroupDownAsync(group);
    }
}
