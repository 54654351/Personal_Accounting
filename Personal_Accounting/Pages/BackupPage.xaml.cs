using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class BackupPage : ContentPage
{
    private readonly BackupPageModel _model;

    public BackupPage(BackupPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _model.Load();
    }

    private void OnToggle(object sender, ToggledEventArgs e)
    {
        if (sender is Switch { BindingContext: BackupRow row })
            _model.SetToggle(row);
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");
}
