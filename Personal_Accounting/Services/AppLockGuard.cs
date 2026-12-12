using Personal_Accounting.Pages;

namespace Personal_Accounting.Services;

/// <summary>
/// 统一管理应用锁的显示与前后台触发，避免重复弹出多个验证页。
/// </summary>
public sealed class AppLockGuard
{
    private readonly IServiceProvider _services;
    private readonly AppSettings _settings;
    private readonly IAppLockService _auth;

    private readonly SemaphoreSlim _gate = new(1, 1);

    private bool _initialized;
    private bool _showing;
    private bool _pendingLock;
    private bool _authenticating;
    private bool _retryScheduled;
    private DateTime _ignoreActivationUntil = DateTime.MinValue;

    public AppLockGuard(IServiceProvider services, AppSettings settings, IAppLockService auth)
    {
        _services = services;
        _settings = settings;
        _auth = auth;
    }

    /// <summary>设置页开启 / 关闭应用锁前调用；返回系统验证结果。</summary>
    public Task<AppAuthResult> AuthenticateAsync(string reason) => AuthenticateCoreAsync(reason);

    private async Task<AppAuthResult> AuthenticateCoreAsync(string reason)
    {
        _authenticating = true;
        try
        {
            return await _auth.AuthenticateAsync(reason);
        }
        finally
        {
            // 系统验证界面返回时通常还会触发一次窗口激活，短时间内不要把它误判为“从后台回来”。
            _ignoreActivationUntil = DateTime.Now.AddSeconds(2);
            _authenticating = false;
        }
    }

    /// <summary>窗口首次激活：已开启应用锁时立即加锁。</summary>
    public async Task OnWindowActivatedAsync()
    {
        if (!_settings.BiometricUnlock) return;

        if (!_initialized)
        {
            _initialized = true;
            _pendingLock = true;
        }

        if (_authenticating || _showing || DateTime.Now < _ignoreActivationUntil) return;
        if (!_pendingLock) return;

        // 旧版本残留开关 / 用户已删除全部系统凭证：自动停用，避免无法进入自己的数据。
        var availability = await _auth.CheckAvailableAsync();
        if (availability.Status == AppAuthStatus.NotConfigured)
        {
            _settings.BiometricUnlock = false;
            _pendingLock = false;
            AppSettings.BumpUiVersion();
            AppDiagnostics.Log($"系统验证不可配置，已自动关闭应用锁：{availability.Message}");
            try
            {
                await Shell.Current.DisplayAlert("应用锁已自动关闭",
                    "设备已没有可用的指纹、人脸或锁屏密码，为避免无法进入应用，本次已关闭应用锁。你可以在设置中重新开启。", "好");
            }
            catch
            {
                // 启动早期可能还没有可用于弹窗的 XamlRoot。
            }
            return;
        }

        _pendingLock = false;
        await ShowLockPageAsync();
    }

    /// <summary>锁页是否正在显示；供 Android 返回键分发优先拦截。</summary>
    public bool IsLockPageVisible => _showing;

    /// <summary>窗口进入后台（Android Stopped / Windows Deactivated）。</summary>
    public void OnWindowBackgrounded()
    {
        if (!_settings.BiometricUnlock || _showing || _authenticating) return;
        _pendingLock = true;
    }

    /// <summary>用户刚刚在设置里完成开启：本次使用不立刻锁定。</summary>
    public void MarkUnlocked()
    {
        _pendingLock = false;
        _ignoreActivationUntil = DateTime.Now.AddSeconds(2);
    }

    private async Task ShowLockPageAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_showing || !_settings.BiometricUnlock) return;
            _showing = true;

            // 等 Shell 与当前 Activity 就绪；冷启动早期可能还拿不到导航对象。
            Page? page = null;
            for (var i = 0; i < 30; i++)
            {
                page = Application.Current?.Windows.FirstOrDefault()?.Page;
                if (page?.Navigation != null && Shell.Current != null) break;
                await Task.Delay(100);
            }

            if (page?.Navigation == null)
            {
                _showing = false;
                _pendingLock = true;
                AppDiagnostics.Log("应用锁暂时无法显示：未找到应用导航，稍后自动重试。");
                ScheduleRetry();
                return;
            }

            var lockPage = _services.GetRequiredService<AppLockPage>();
            lockPage.UnlockCompleted += OnLockPageClosed;
            await MainThread.InvokeOnMainThreadAsync(async () =>
                await page.Navigation.PushModalAsync(lockPage, animated: false));
            _showing = true;
        }
        catch (Exception ex)
        {
            _showing = false;
            _pendingLock = true;
            AppDiagnostics.Log("显示应用锁页面失败，稍后自动重试。", ex);
            ScheduleRetry();
        }
        finally
        {
            _gate.Release();
        }
    }

    private void OnLockPageClosed()
    {
        _showing = false;
        _pendingLock = false;
        _ignoreActivationUntil = DateTime.Now.AddSeconds(2);
    }

    /// <summary>冷启动导航尚未就绪等异常情况下，1 秒后重试，避免漏锁。</summary>
    private void ScheduleRetry()
    {
        if (_retryScheduled || !_settings.BiometricUnlock) return;
        _retryScheduled = true;
        _ = Task.Run(async () =>
        {
            await Task.Delay(1000);
            _retryScheduled = false;
            if (_pendingLock && !_showing && _settings.BiometricUnlock)
                await ShowLockPageAsync();
        });
    }
}
