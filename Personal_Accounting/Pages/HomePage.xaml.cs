using Personal_Accounting.Models;
using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class HomePage : ContentPage
{
    private readonly HomePageModel _model;

    public HomePage(HomePageModel model)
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

    private async void OnTransactionSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not TransactionItem item) return;
        RecordsView.SelectedItem = null;
        await Shell.Current.GoToAsync($"detail?id={item.Id}");
    }

    private void OnLedgerTitleClicked(object sender, EventArgs e)
        => _model.ToggleLedgerMenuCommand.Execute(null);

    private void OnLedgerClicked(object sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: LedgerItem item }) return;
        _model.SwitchLedgerCommand.Execute(item);
    }
}
