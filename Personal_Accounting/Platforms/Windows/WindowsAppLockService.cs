#if WINDOWS
using Windows.Security.Credentials.UI;
using WinRT.Interop;

namespace Personal_Accounting.Services;

/// <summary>
/// Windows Hello 验证：指纹、人脸或设备 PIN 均由 Windows 安全中心处理。
/// 桌面程序必须通过 UserConsentVerifierInterop 绑定当前窗口句柄。
/// </summary>
public sealed class WindowsAppLockService : IAppLockService
{
    private readonly AppSettings _settings;

    public WindowsAppLockService(AppSettings settings) => _settings = settings;

    public bool IsEnabled => _settings.BiometricUnlock;

    public async Task<AppAuthResult> CheckAvailableAsync()
    {
        try
        {
            var availability = await UserConsentVerifier.CheckAvailabilityAsync();
            return ToAvailabilityResult(availability);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("检查 Windows Hello 可用性失败。", ex);
            return AppAuthResult.Unavailable("无法检查 Windows Hello，请确认系统已设置 PIN、指纹或人脸。");
        }
    }

    public async Task<AppAuthResult> AuthenticateAsync(string reason)
    {
        try
        {
            var window = Application.Current?.Windows.FirstOrDefault();
            if (window?.Handler?.PlatformView is not Microsoft.UI.Xaml.Window nativeWindow)
                return AppAuthResult.Fail("暂时无法获取应用窗口，请稍后重试。");

            var hwnd = WindowNative.GetWindowHandle(nativeWindow);
            var result = await UserConsentVerifierInterop.RequestVerificationForWindowAsync(hwnd, reason);
            return ToVerificationResult(result);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("Windows Hello 验证失败。", ex);
            return AppAuthResult.Fail("无法打开 Windows Hello 验证，请确认系统已设置 PIN、指纹或人脸。");
        }
    }

    private static AppAuthResult ToAvailabilityResult(UserConsentVerifierAvailability availability) => availability switch
    {
        UserConsentVerifierAvailability.Available => AppAuthResult.Ok(),
        UserConsentVerifierAvailability.DeviceNotPresent => AppAuthResult.NotConfigured("此电脑没有可用的 Windows Hello 设备。"),
        UserConsentVerifierAvailability.NotConfiguredForUser => AppAuthResult.NotConfigured(
            "当前 Windows 账户尚未设置 PIN、指纹或人脸，请先在系统「设置 → 账户 → 登录选项」中配置。"),
        UserConsentVerifierAvailability.DisabledByPolicy => AppAuthResult.NotConfigured("Windows Hello 已被系统策略禁用。"),
        UserConsentVerifierAvailability.DeviceBusy => AppAuthResult.Unavailable("Windows Hello 设备正忙，请稍后再试。"),
        _ => AppAuthResult.Unavailable("当前设备无法使用 Windows Hello。"),
    };

    private static AppAuthResult ToVerificationResult(UserConsentVerificationResult result) => result switch
    {
        UserConsentVerificationResult.Verified => AppAuthResult.Ok(),
        UserConsentVerificationResult.Canceled => AppAuthResult.Cancel(),
        UserConsentVerificationResult.DeviceNotPresent => AppAuthResult.Unavailable("此电脑没有可用的 Windows Hello 设备。"),
        UserConsentVerificationResult.NotConfiguredForUser => AppAuthResult.Unavailable(
            "当前 Windows 账户尚未设置 PIN、指纹或人脸，请先在系统「设置 → 账户 → 登录选项」中配置。"),
        UserConsentVerificationResult.DisabledByPolicy => AppAuthResult.Unavailable("Windows Hello 已被系统策略禁用。"),
        UserConsentVerificationResult.DeviceBusy => AppAuthResult.Unavailable("Windows Hello 设备正忙，请稍后再试。"),
        UserConsentVerificationResult.RetriesExhausted => AppAuthResult.Fail("尝试次数过多，请稍后再试或使用 Windows 登录 PIN。"),
        _ => AppAuthResult.Fail("Windows Hello 验证未完成。"),
    };
}
#endif
