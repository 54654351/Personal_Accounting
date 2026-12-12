using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class BillExportPageModel : ObservableObject
{
    private static readonly string[] DateRanges = { "所有时间", "本月", "上月", "今年", "自定义" };
    private static readonly string[] Methods = { "保存到本地", "发送到邮箱" };
    private static readonly string[] Formats = { "Excel 文件", "CSV 文件", "ZIP 压缩包" };

    private readonly TransactionRepository _transactions;
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;
    private readonly LedgerRepository _ledgers;
    private readonly TagRepository _tags;
    private readonly LedgerContext _ledger;

    public BillExportPageModel(
        TransactionRepository transactions,
        CategoryRepository categories,
        AccountRepository accounts,
        LedgerRepository ledgers,
        TagRepository tags,
        LedgerContext ledger)
    {
        _transactions = transactions;
        _categories = categories;
        _accounts = accounts;
        _ledgers = ledgers;
        _tags = tags;
        _ledger = ledger;
    }

    [ObservableProperty] private string dateRangeText = "所有时间";
    [ObservableProperty] private string ledgerText = "所有账本";
    [ObservableProperty] private string methodText = "保存到本地";
    [ObservableProperty] private string formatText = "Excel 文件";
    [ObservableProperty] private string countText = "共 0 条账单数据";
    [ObservableProperty] private bool isBusy;

    /// <summary>是否选择了「自定义」日期范围：选中后页面上出现起止日期选择器。</summary>
    [ObservableProperty] private bool isCustomRange;
    [ObservableProperty] private DateTime customStart = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    [ObservableProperty] private DateTime customEnd = DateTime.Today;

    /// <summary>已设置文件加密密码时，导出文件会追加 .enc 并在页面上给出提示。</summary>
    [ObservableProperty] private bool hasEncryption;
    [ObservableProperty] private string encryptionHint = "";

    public async Task LoadAsync()
    {
        await _ledger.EnsureValidAsync();
        HasEncryption = await FileEncryptionService.HasPasswordAsync();
        EncryptionHint = HasEncryption
            ? "已开启文件加密：导出的文件会以 .enc 结尾，需要在本应用「账单导入」或「数据备份」中输入密码解密。"
            : "";
        await RefreshCountAsync();
    }

    partial void OnDateRangeTextChanged(string value)
    {
        IsCustomRange = value == "自定义";
        _ = RefreshCountAsync();
    }

    partial void OnLedgerTextChanged(string value) => _ = RefreshCountAsync();

    partial void OnCustomStartChanged(DateTime value) => _ = RefreshCountAsync();
    partial void OnCustomEndChanged(DateTime value) => _ = RefreshCountAsync();

    [RelayCommand]
    private async Task PickDateRangeAsync()
    {
        var choice = await Shell.Current.DisplayActionSheet("日期范围", "取消", null, DateRanges);
        if (DateRanges.Contains(choice)) DateRangeText = choice;
    }

    [RelayCommand]
    private async Task PickLedgerAsync()
    {
        var ledgers = await _ledgers.GetAllAsync();
        var options = new List<string> { "所有账本" };
        options.AddRange(ledgers.Select(l => l.Name).Distinct());

        var choice = await Shell.Current.DisplayActionSheet("账本", "取消", null, options.ToArray());
        if (!string.IsNullOrEmpty(choice) && options.Contains(choice)) LedgerText = choice;
    }

    [RelayCommand]
    private async Task PickMethodAsync()
    {
        var choice = await Shell.Current.DisplayActionSheet("导出方式", "取消", null, Methods);
        if (Methods.Contains(choice)) MethodText = choice;
    }

    [RelayCommand]
    private async Task PickFormatAsync()
    {
        var choice = await Shell.Current.DisplayActionSheet("文件格式", "取消", null, Formats);
        if (Formats.Contains(choice)) FormatText = choice;
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        if (IsBusy) return;

        if (IsCustomRange && CustomEnd.Date < CustomStart.Date)
        {
            await Shell.Current.DisplayAlert("日期范围有误", "结束日期不能早于开始日期，请重新选择。", "好");
            return;
        }

        try
        {
            IsBusy = true;
            var rows = await BuildRowsAsync();

            if (rows.Count == 0)
            {
                await Shell.Current.DisplayAlert("没有数据", "当前筛选条件下没有可导出的账单。", "好");
                return;
            }

            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmm");
            byte[] bytes;
            string fileName;
            if (FormatText.StartsWith("ZIP"))
            {
                fileName = $"账单_{stamp}.zip";
                bytes = BillFileService.CreateZip(rows, $"账单_{stamp}.xlsx");
            }
            else if (FormatText.StartsWith("Excel"))
            {
                fileName = $"账单_{stamp}.xlsx";
                bytes = BillFileService.CreateXlsx(rows);
            }
            else
            {
                fileName = $"账单_{stamp}.csv";
                bytes = BillFileService.CreateCsv(rows);
            }

            // 用户设置过文件加密密码时，三种格式统一用口令加密后再保存 / 分享。
            var password = await FileEncryptionService.GetPasswordAsync();
            if (!string.IsNullOrEmpty(password))
            {
                bytes = FileEncryptionService.Encrypt(bytes, password);
                fileName = FileEncryptionService.WithSuffix(fileName);
            }

            if (MethodText == "发送到邮箱")
                await BillTransferActions.ShareFileAsync(fileName, bytes);
            else
                await BillTransferActions.SaveAsync(fileName, bytes);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("导出失败", ex.Message, "好");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RefreshCountAsync()
    {
        try
        {
            var targets = await GetTargetLedgersAsync();
            var (start, end) = GetRange();
            var total = 0;
            foreach (var ledger in targets)
                total += (await _transactions.GetRangeAsync(ledger.Id, start, end)).Count;

            CountText = $"共 {total} 条账单数据";
        }
        catch
        {
            CountText = "共 0 条账单数据";
        }
    }

    private async Task<List<Ledger>> GetTargetLedgersAsync()
    {
        var ledgers = await _ledgers.GetAllAsync();
        return LedgerText == "所有账本"
            ? ledgers
            : ledgers.Where(l => l.Name == LedgerText).ToList();
    }

    private (DateTime Start, DateTime EndExclusive) GetRange()
    {
        var now = DateTime.Now;
        return DateRangeText switch
        {
            "本月" => (new DateTime(now.Year, now.Month, 1), new DateTime(now.Year, now.Month, 1).AddMonths(1)),
            "上月" => (new DateTime(now.Year, now.Month, 1).AddMonths(-1), new DateTime(now.Year, now.Month, 1)),
            "今年" => (new DateTime(now.Year, 1, 1), new DateTime(now.Year + 1, 1, 1)),
            "自定义" => CustomRange(),
            _ => (new DateTime(2000, 1, 1), now.Date.AddDays(1)),
        };
    }

    /// <summary>自定义区间：起止日期都包含当天；用户把先后顺序选反时自动交换。</summary>
    private (DateTime Start, DateTime EndExclusive) CustomRange()
    {
        var start = CustomStart.Date;
        var end = CustomEnd.Date;
        if (end < start) (start, end) = (end, start);
        return (start, end.AddDays(1));
    }

    private async Task<List<BillExportRow>> BuildRowsAsync()
    {
        var (start, end) = GetRange();
        var targets = await GetTargetLedgersAsync();

        var categories = (await _categories.GetAllAsync()).ToDictionary(c => c.Id);
        var tags = (await _tags.GetAllAsync()).ToDictionary(t => t.Id, t => t.Name);
        var ledgerNames = (await _ledgers.GetAllAsync()).ToDictionary(l => l.Id, l => l.Name);

        var rows = new List<BillExportRow>();
        foreach (var ledger in targets)
        {
            var accounts = (await _accounts.GetAllAsync(ledger.Id)).ToDictionary(a => a.Id, a => a.Name);
            var list = await _transactions.GetRangeAsync(ledger.Id, start, end);

            foreach (var tx in list)
            {
                categories.TryGetValue(tx.CategoryId, out var category);
                var parentName = "";
                var subName = "";
                if (category != null)
                {
                    if (category.ParentId != 0)
                    {
                        subName = category.Name;
                        if (categories.TryGetValue(category.ParentId, out var parent)) parentName = parent.Name;
                    }
                    else parentName = category.Name;
                }

                var amountYuan = tx.Amount / 100m;
                rows.Add(new BillExportRow
                {
                    Date = tx.OccurredAt.ToString("yyyy-MM-dd HH:mm"),
                    Type = tx.Type switch
                    {
                        TxType.Income => "收入",
                        TxType.Transfer => "转账",
                        _ => "支出",
                    },
                    Amount = tx.Type == TxType.Income ? amountYuan : -amountYuan,
                    Category = parentName,
                    SubCategory = subName,
                    Account = tx.Type == TxType.Transfer
                        ? $"{accounts.GetValueOrDefault(tx.AccountId)} → {accounts.GetValueOrDefault(tx.ToAccountId)}"
                        : accounts.GetValueOrDefault(tx.AccountId) ?? "",
                    Ledger = ledgerNames.GetValueOrDefault(tx.LedgerId) ?? ledger.Name,
                    Note = tx.Note,
                    Currency = string.IsNullOrEmpty(tx.Currency) || tx.OriginalAmount <= 0
                        ? ""
                        : CurrencyService.FormatOriginal(tx.Currency, tx.OriginalAmount),
                    Tags = string.Join(",", tx.TagIds
                        .Select(id => tags.GetValueOrDefault(id))
                        .Where(n => !string.IsNullOrEmpty(n))),
                });
            }
        }

        return rows.OrderByDescending(r => r.Date).ToList();
    }
}
