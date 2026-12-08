using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class BillExportPage : ContentPage
{
    private readonly BillExportPageModel _model;

    public BillExportPage(BillExportPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _model.LoadAsync();
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e)
        => await Shell.Current.GoToAsync("..");
}
