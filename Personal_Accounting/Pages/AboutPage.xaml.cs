using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class AboutPage : ContentPage
{
    public AboutPage(AboutPageModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");
}
