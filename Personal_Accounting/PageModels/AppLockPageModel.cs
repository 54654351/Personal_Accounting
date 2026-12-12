using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>全屏应用锁：覆盖在 Shell 之上，验证成功前不显示任何账单内容。</summary>
public partial class AppLockPageModel : ObservableObject
{
    private readonly IAppLockService _auth;

    public AppLockPageModel(IAppLockService auth) => _auth = auth;

    [ObservableProperty] private string statusText = "需要验证身份后进入记账";
    [ObservableProperty] private string detailText = "支持指纹、人脸、锁屏密码或图案";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool hasError;

    /// <summary>验证通过时由页面设置，用于关闭模态锁页。</summary>
    public event Action? Unlocked;

    [RelayCommand]
    private async Task UnlockAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        HasError = false;
        StatusText = "正在等待系统验证…";

        try
        {
            var result = await _auth.AuthenticateAsync("验证身份以进入周家记账");
            if (result.IsVerified)
            {
                Unlocked?.Invoke();
                return;
            }

            StatusText = result.Status == AppAuthStatus.NotAvailable
                ? "当前无法使用系统验证"
                : "尚未完成身份验证";
            DetailText = result.Message;
            HasError = true;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
