using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class QuickAddPage : ContentPage
{
    private readonly QuickAddPageModel _model;

#if ANDROID
    private Android.Views.View? _decorView;
#endif

    public QuickAddPage(QuickAddPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _model.InitializeAsync();
#if ANDROID
            AttachKeyboardWatcher();
#endif
            await Task.Delay(120);
            InputEditor.Focus();
        }
        catch (Exception ex)
        {
            await Services.UiFeedback.AlertAsync(this, "加载失败", ex.Message);
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
#if ANDROID
        DetachKeyboardWatcher();
#endif
    }

    private async void OnBackdropTapped(object sender, TappedEventArgs e) =>
        await Shell.Current.GoToAsync("..");

    private async void OnTagTapped(object sender, TappedEventArgs e) =>
        await DisplayAlert("标签", "标签功能将在后续版本开放，可先直接输入内容。", "好");

    private async void OnReimburseTapped(object sender, TappedEventArgs e) =>
        await DisplayAlert("报销", "报销功能将在后续版本开放。", "好");

#if ANDROID
    private void AttachKeyboardWatcher()
    {
        _decorView = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView;
        if (_decorView?.ViewTreeObserver != null)
            _decorView.ViewTreeObserver.GlobalLayout += OnGlobalLayout;
    }

    private void DetachKeyboardWatcher()
    {
        if (_decorView?.ViewTreeObserver != null)
            _decorView.ViewTreeObserver.GlobalLayout -= OnGlobalLayout;
        _decorView = null;
    }

    /// <summary>Android 15+ 上 adjustResize 失效，这里按键盘高度把输入面板抬起来</summary>
    private void OnGlobalLayout(object? sender, EventArgs e)
    {
        if (_decorView == null) return;

        var rect = new Android.Graphics.Rect();
        _decorView.GetWindowVisibleDisplayFrame(rect);
        var height = _decorView.RootView?.Height ?? _decorView.Height;
        var keyboardPx = Math.Max(0, height - rect.Bottom);

        var density = DeviceDisplay.MainDisplayInfo.Density;
        if (density <= 0) density = 3;
        var keyboardDp = keyboardPx / density;

        // 小于 80dp 视为导航栏等正常遮挡，不算键盘
        if (keyboardDp < 80) keyboardDp = 0;

        SheetBorder.Margin = new Thickness(10, 0, 10, 10 + keyboardDp);
    }
#endif
}
