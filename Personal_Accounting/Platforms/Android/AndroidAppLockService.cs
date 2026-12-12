using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Biometric;
using AndroidX.Core.Content;
using FragmentActivity = AndroidX.Fragment.App.FragmentActivity;

namespace Personal_Accounting.Services;

/// <summary>
/// Android 系统身份验证：BiometricPrompt 允许指纹 / 人脸 / 锁屏密码、PIN、图案。
/// 所有验证均由 Android 系统完成，应用不读取或保存生物特征。
/// </summary>
public sealed class AndroidAppLockService : IAppLockService
{
    private readonly AppSettings _settings;

    public AndroidAppLockService(AppSettings settings) => _settings = settings;

    public bool IsEnabled => _settings.BiometricUnlock;

    public Task<AppAuthResult> CheckAvailableAsync()
    {
        var activity = Platform.CurrentActivity as FragmentActivity;
        if (activity == null)
            return Task.FromResult(AppAuthResult.Unavailable("暂时无法获取当前页面，请稍后重试。"));

        try
        {
            var manager = BiometricManager.From(activity);
            // Authenticators 必须与下方 PromptInfo 完全一致，否则部分机型会直接报 -2。
            var can = manager.CanAuthenticate(BiometricManager.Authenticators.BiometricWeak |
                                              BiometricManager.Authenticators.DeviceCredential);
            return Task.FromResult(can switch
            {
                BiometricManager.BiometricSuccess => AppAuthResult.Ok(),
                BiometricManager.BiometricErrorNoHardware => AppAuthResult.NotConfigured("此设备不支持系统生物识别或锁屏验证。"),
                BiometricManager.BiometricErrorHwUnavailable => AppAuthResult.Unavailable("系统验证硬件当前不可用，请稍后再试。"),
                BiometricManager.BiometricErrorNoneEnrolled => AppAuthResult.NotConfigured(
                    "设备尚未录入指纹、人脸或锁屏密码。请先在系统设置中录入后再开启。"),
                BiometricManager.BiometricErrorSecurityUpdateRequired => AppAuthResult.NotConfigured(
                    "系统安全版本过低，无法使用锁屏验证。"),
                _ => AppAuthResult.Unavailable($"当前设备无法使用应用锁（系统状态 {can}）。"),
            });
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("检查 Android 应用锁可用性失败。", ex);
            return Task.FromResult(AppAuthResult.Unavailable("无法检查系统验证方式，请确认已设置锁屏密码或录入指纹。"));
        }
    }

    public async Task<AppAuthResult> AuthenticateAsync(string reason)
    {
        var activity = Platform.CurrentActivity as FragmentActivity;
        if (activity == null) return AppAuthResult.Fail("暂时无法获取当前页面，请稍后重试。");

        var available = await CheckAvailableAsync();
        if (!available.IsVerified) return available;

        var source = new TaskCompletionSource<AppAuthResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        await activity.RunOnUiThreadAsync(() =>
        {
            try
            {
                var executor = ContextCompat.GetMainExecutor(activity)
                               ?? throw new InvalidOperationException("无法获取 Android 主线程执行器。");
                var callback = new AuthenticationCallback(source);
                var prompt = new BiometricPrompt(activity, executor, callback);

                var info = new BiometricPrompt.PromptInfo.Builder()
                    .SetTitle("应用锁")
                    .SetSubtitle(reason)
                    // 允许使用锁屏密码 / PIN / 图案；设置 NegativeButtonText 与 DeviceCredential 互斥，不能同时调用。
                    .SetAllowedAuthenticators(BiometricManager.Authenticators.BiometricWeak |
                                               BiometricManager.Authenticators.DeviceCredential)
                    .SetConfirmationRequired(false)
                    .Build();

                prompt.Authenticate(info);
            }
            catch (Exception ex)
            {
                AppDiagnostics.Log("拉起 Android 系统验证失败。", ex);
                source.TrySetResult(AppAuthResult.Fail("无法打开系统验证，请确认已设置锁屏密码或录入指纹。"));
            }
        });

        return await source.Task;
    }

    private sealed class AuthenticationCallback : BiometricPrompt.AuthenticationCallback
    {
        private readonly TaskCompletionSource<AppAuthResult> _source;

        public AuthenticationCallback(TaskCompletionSource<AppAuthResult> source) => _source = source;

        public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult result)
            => _source.TrySetResult(AppAuthResult.Ok());

        public override void OnAuthenticationError(int errorCode, Java.Lang.ICharSequence? errString)
        {
            var message = errString?.ToString() ?? "验证未完成";
            // 5 = ERROR_CANCELED，10 = ERROR_USER_CANCELED，13 = ERROR_NEGATIVE_BUTTON
            var canceled = errorCode is 5 or 10 or 13;
            _source.TrySetResult(canceled
                ? AppAuthResult.Cancel()
                : AppAuthResult.Fail($"验证失败：{message}"));
        }

        public override void OnAuthenticationFailed()
        {
            // 单次指纹不匹配时系统会继续等待下一次尝试，不能在这里结束整个验证。
        }
    }
}

internal static class AndroidActivityExtensions
{
    public static Task RunOnUiThreadAsync(this Activity activity, Action action)
    {
        if (Looper.MyLooper() == Looper.MainLooper)
        {
            action();
            return Task.CompletedTask;
        }

        var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        activity.RunOnUiThread(() =>
        {
            try
            {
                action();
                source.TrySetResult(true);
            }
            catch (Exception ex)
            {
                source.TrySetException(ex);
            }
        });
        return source.Task;
    }
}
