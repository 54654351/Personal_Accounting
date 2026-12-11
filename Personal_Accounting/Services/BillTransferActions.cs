using CommunityToolkit.Maui.Storage;

namespace Personal_Accounting.Services;

/// <summary>保存 / 分享导出文件的公共逻辑</summary>
public static class BillTransferActions
{
    /// <summary>生成并保存一份 Excel 导入模板</summary>
    public static async Task DownloadTemplateAsync()
    {
        var rows = new List<BillExportRow>
        {
            new()
            {
                Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Type = "支出",
                Amount = -10.45m,
                Category = "食品餐饮",
                SubCategory = "午餐",
                Account = "现金",
                Ledger = "日常账本",
                Note = "示例账单（可删除）",
            },
            new()
            {
                Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Type = "收入",
                Amount = 100.00m,
                Category = "职业收入",
                SubCategory = "工资",
                Account = "银行卡",
                Ledger = "日常账本",
                Note = "示例账单（可删除）",
            },
        };

        var bytes = BillFileService.CreateXlsx(rows);
        await SaveAsync("账单导入模板.xlsx", bytes);
    }

    /// <summary>保存到本地（系统文件保存对话框）</summary>
    public static async Task<bool> SaveAsync(string fileName, byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            var result = await FileSaver.Default.SaveAsync(fileName, ms, CancellationToken.None);
            if (result.IsSuccessful)
            {
                await UiFeedback.ToastAsync($"已保存：{result.FilePath}");
                return true;
            }

            // 用户主动取消保存对话框时静默返回
            if (result.Exception is OperationCanceledException) return false;
            if (!string.IsNullOrEmpty(result.Exception?.Message))
                await UiFeedback.ToastAsync($"保存失败：{result.Exception.Message}");
            return false;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            await UiFeedback.ToastAsync($"保存失败：{ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 分享文件（可发送到邮箱、微信等）。
    /// 未打包的 Windows 桌面应用可能没有系统分享面板，此时退回「另存为」，避免导出功能直接失败。
    /// </summary>
    public static async Task ShareAsync(string fileName, string filePath, string title = "分享文件")
    {
        try
        {
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = title,
                File = new ShareFile(filePath),
            });
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("系统分享不可用，改为另存为。", ex);
            await SaveAsync(fileName, await File.ReadAllBytesAsync(filePath));
        }
    }

    /// <summary>把内存中的文件写到缓存后分享</summary>
    public static async Task ShareFileAsync(string fileName, byte[] bytes)
    {
        var path = Path.Combine(FileSystem.CacheDirectory, fileName);
        await File.WriteAllBytesAsync(path, bytes);
        await ShareAsync(fileName, path, "导出账单");
    }
}
