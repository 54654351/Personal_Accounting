using Personal_Accounting.PageModels;
using Personal_Accounting.Services;

namespace Personal_Accounting.Pages;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsPageModel _model;

    public SettingsPage(SettingsPageModel model)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        InitializeComponent();
        PerfTrace.Log($"settings ctor InitializeComponent={sw.ElapsedMilliseconds}ms");
        BindingContext = _model = model;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        PerfTrace.Log("settings OnAppearing");
        // 数据只有 30 行且列表已虚拟化，直接填，不再延迟等转场（原来空等 120ms 更显卡）
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _model.Load();
        PerfTrace.Log($"settings Load={sw.ElapsedMilliseconds}ms");
    }

    private bool _layoutLogged;

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (_layoutLogged || width <= 0 || height <= 0) return;
        _layoutLogged = true;
        PerfTrace.Log($"settings first layout {width:F0}x{height:F0} 控件数={this.GetVisualTreeDescendants().Count()}");
    }

    private async void OnToggle(object sender, ToggledEventArgs e)
    {
        if (sender is Switch { BindingContext: SettingsItem item })
            await _model.SetToggleAsync(item);
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) =>
        await Shell.Current.GoToAsync("..", animate: false);
}
