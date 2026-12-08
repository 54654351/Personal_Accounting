using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class ImportExportPage : ContentPage
{
    private readonly ImportExportPageModel _model;

    public ImportExportPage(ImportExportPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e)
        => await Shell.Current.GoToAsync("..");

    private async void OnRowClicked(object sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TransferEntry entry }) return;
        await _model.HandleAsync(entry);
    }
}
