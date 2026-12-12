namespace Personal_Accounting.Services;

/// <summary>系统身份验证结果。</summary>
public enum AppAuthStatus
{
    Verified,
    Canceled,
    NotAvailable,
    /// <summary>设备没有验证硬件，或尚未设置任何系统锁屏凭证；应用锁无法继续工作。</summary>
    NotConfigured,
    Failed,
}

public sealed record AppAuthResult(AppAuthStatus Status, string Message)
{
    public bool IsVerified => Status == AppAuthStatus.Verified;

    public static AppAuthResult Ok() => new(AppAuthStatus.Verified, "验证成功");
    public static AppAuthResult Cancel() => new(AppAuthStatus.Canceled, "已取消验证");
    public static AppAuthResult Unavailable(string message) => new(AppAuthStatus.NotAvailable, message);
    public static AppAuthResult NotConfigured(string message) => new(AppAuthStatus.NotConfigured, message);
    public static AppAuthResult Fail(string message) => new(AppAuthStatus.Failed, message);
}

/// <summary>
/// 应用锁：只借助系统已录入的指纹 / 人脸 / 锁屏密码（Windows 为 Windows Hello / PIN），
/// 应用本身不采集、不保存任何生物特征，也不提供独立密码或绕过入口。
/// </summary>
public interface IAppLockService
{
    bool IsEnabled { get; }

    /// <summary>设备当前是否具备可用的系统验证方式。</summary>
    Task<AppAuthResult> CheckAvailableAsync();

    /// <summary>弹出系统验证；成功返回 Verified。</summary>
    Task<AppAuthResult> AuthenticateAsync(string reason);
}
