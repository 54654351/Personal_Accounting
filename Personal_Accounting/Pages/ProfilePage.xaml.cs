using Personal_Accounting.PageModels;
using Personal_Accounting.Services;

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

    /// <summary>九宫格格子：没有配置路由的入口只提示「后续开放」</summary>
    private async void OnTileTapped(object sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not ProfileEntry entry) return;
        var route = string.IsNullOrEmpty(entry.Route) ? "placeholder" : entry.Route;
        var param = string.IsNullOrEmpty(entry.Param) ? entry.Title : entry.Param;
        PerfTrace.Tap();
        await _model.OpenAsync(route, param);
        PerfTrace.Log($"tile -> {route}/{param} 导航返回");
    }

    private async void OnRowTapped(object sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not ProfileRow row) return;
        PerfTrace.Tap();
        await _model.OpenAsync(row.Route, row.Param);
        PerfTrace.Log($"row -> {row.Route} 导航返回");
    }
}
