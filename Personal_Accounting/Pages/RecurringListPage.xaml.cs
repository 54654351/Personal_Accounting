using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class RecurringListPage : ContentPage
{
    private readonly RecurringListPageModel _model;

    public RecurringListPage(RecurringListPageModel model)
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

    private async void OnCloseTapped(object sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");
}
