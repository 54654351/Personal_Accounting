using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class BackupPage : ContentPage
{
    private readonly BackupPageModel _model;

    public BackupPage(BackupPageModel model)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        InitializeComponent();
        PerfTrace.Log($"backup ctor InitializeComponent={sw.ElapsedMilliseconds}ms");
        BindingContext = _model = model;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _model.Load();
        PerfTrace.Log($"backup Load={sw.ElapsedMilliseconds}ms groups={_model.Groups.Count}");
    }

    private bool _layoutLogged;

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (_layoutLogged || width <= 0 || height <= 0) return;
        _layoutLogged = true;
        PerfTrace.Log($"backup first layout {width:F0}x{height:F0} 控件数={this.GetVisualTreeDescendants().Count()}");
    }

    private void OnToggle(object sender, ToggledEventArgs e)
    {
        if (sender is Switch { BindingContext: BackupRow row })
            _model.SetToggle(row);
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) =>
        await Shell.Current.GoToAsync("..", animate: false);
}
