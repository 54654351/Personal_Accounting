using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class BudgetPage : ContentPage
{
    private readonly BudgetPageModel _model;

    public BudgetPage(BudgetPageModel model)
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
            await DisplayAlert("提示", ex.Message, "好");
        }
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");
}
