using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class ProfilePage : ContentPage
{
    private readonly ProfilePageModel _model;

    public ProfilePage(ProfilePageModel model)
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

    private async void OnEditNicknameTapped(object sender, TappedEventArgs e) => await _model.ChangeNicknameAsync();

    private async void OnTileSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ProfileEntry entry) return;
        TilesView.SelectedItem = null;
        var route = string.IsNullOrEmpty(entry.Route) ? "placeholder" : entry.Route;
        var param = string.IsNullOrEmpty(entry.Param) ? entry.Title : entry.Param;
        await _model.OpenAsync(route, param);
    }

    private async void OnRowClicked(object sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: ProfileRow row }) return;
        await _model.OpenAsync(row.Route, row.Param);
    }
}
