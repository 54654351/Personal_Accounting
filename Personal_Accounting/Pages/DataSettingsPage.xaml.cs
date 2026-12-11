using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class DataSettingsPage : ContentPage
{
    private readonly DataSettingsPageModel _model;

    public DataSettingsPage(DataSettingsPageModel model)
    {
        InitializeComponent();
        _model = model;
        BindingContext = model;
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

    private async void OnCloseTapped(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");

    private async void OnOptionSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not StatOptionItem item) return;
        OptionsView.SelectedItem = null;
        await _model.SelectAsync(item);
    }
}
