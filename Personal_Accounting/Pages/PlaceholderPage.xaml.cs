using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class PlaceholderPage : ContentPage
{
    public PlaceholderPage(PlaceholderPageModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");
}
