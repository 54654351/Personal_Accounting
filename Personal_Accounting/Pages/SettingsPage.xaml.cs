using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsPageModel _model;

    public SettingsPage(SettingsPageModel model)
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
        if (sender is Switch { BindingContext: SettingsItem item })
            _model.SetToggle(item);
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");
}
