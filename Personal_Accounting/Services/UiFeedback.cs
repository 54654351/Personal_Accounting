using CommunityToolkit.Maui.Alerts;

namespace Personal_Accounting.Services;

/// <summary>
/// 弹窗与轻提示的安全封装。
/// Windows 上页面还没挂到窗口树时弹 ContentDialog 会抛「no XamlRoot」，
/// 这个异常在 WinUI 里会直接终止进程，所以统一在这里等待页面就绪并兜底记录日志。
/// </summary>
public static class UiFeedback
{
    /// <summary>显示提示框；页面尚未就绪时短暂等待重试，始终失败则只写日志，不向上抛异常。</summary>
    public static async Task AlertAsync(Page? page, string title, string message, string cancel = "好")
    {
        page ??= Shell.Current?.CurrentPage;
        if (page == null)
        {
            AppDiagnostics.Log($"界面未就绪，提示被丢弃：{title} {message}");
            return;
        }

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                if (page.Window == null || page.Handler == null)
                {
                    await Task.Delay(200);
                    continue;
                }

                await page.DisplayAlert(title, message, cancel);
                return;
            }
            catch (Exception ex)
            {
                AppDiagnostics.Log($"提示框显示失败（第 {attempt} 次）：{title}", ex);
                await Task.Delay(300);
            }
        }
    }

    /// <summary>轻提示；通知权限/应用标识缺失时静默降级为日志，避免影响主流程。</summary>
    public static async Task ToastAsync(string message)
    {
        try
        {
            await Toast.Make(message).Show();
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log($"轻提示显示失败：{message}", ex);
        }
    }
}
