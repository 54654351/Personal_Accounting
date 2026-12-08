using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class SmartKeywordListPage : ContentPage
{
    private readonly SmartKeywordListPageModel _model;

    public SmartKeywordListPage(SmartKeywordListPageModel model)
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

    private async void OnBack(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");

    private async void OnAdd(object? sender, EventArgs e) => await _model.AddAsync();

    private async void OnRowTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not KeywordRow row) return;
        await _model.EditAsync(row);
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not KeywordRow row) return;
        await _model.DeleteAsync(row);
    }
}
