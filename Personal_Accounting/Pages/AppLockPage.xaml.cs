using Personal_Accounting.PageModels;
using Personal_Accounting.Services;

namespace Personal_Accounting.Pages;

/// <summary>
/// 全屏应用锁。使用模态导航覆盖整个 Shell，并拦截系统返回键，
/// 未通过系统验证前不能关闭或绕过。
/// </summary>
public partial class AppLockPage : ContentPage
{
    private readonly AppLockPageModel _model;
    private bool _allowClose;
    private bool _authenticationStarted;

    /// <summary>验证成功、锁页已关闭后触发，供生命周期守卫清理状态。</summary>
    public event Action? UnlockCompleted;

    public AppLockPage(AppLockPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
        _model.Unlocked += OnUnlocked;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_authenticationStarted) return;
        _authenticationStarted = true;
        // 等模态页完成显示再拉起系统验证，避免窗口句柄 / Activity 尚未就绪。
        await Task.Delay(180);
        if (!_allowClose) await _model.UnlockCommand.ExecuteAsync(null);
    }

    private async void OnUnlocked()
    {
        _allowClose = true;
        _model.Unlocked -= OnUnlocked;
        try
        {
            await Navigation.PopModalAsync(animated: false);
            UnlockCompleted?.Invoke();
        }
        catch
        {
            // 页面可能已随窗口销毁，无需再处理。
        }
    }

    protected override bool OnBackButtonPressed()
    {
        // 返回键、手势返回均不能关闭解锁页；用户只能验证成功或把应用切到后台。
        return !_allowClose;
    }
}
