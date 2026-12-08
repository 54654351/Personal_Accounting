using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class BillExportPageModel : ObservableObject
{
    private static readonly string[] DateRanges = { "所有时间", "本月", "上月", "今年" };
    private static readonly string[] Methods = { "保存到本地", "发送到邮箱" };
    private static readonly string[] Formats = { "Excel 文件", "CSV 文件" };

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

    public async Task LoadAsync()
    {
        await _ledger.EnsureValidAsync();
        await RefreshCountAsync();
    }

    partial void OnDateRangeTextChanged(string value) => _ = RefreshCountAsync();
    partial void OnLedgerTextChanged(string value) => _ = RefreshCountAsync();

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

        try
        {
            IsBusy = true;
            var rows = await BuildRowsAsync();

            if (rows.Count == 0)
            {
                await Shell.Current.DisplayAlert("没有数据", "当前筛选条件下没有可导出的账单。", "好");
                return;
            }

            var isExcel = FormatText.StartsWith("Excel");
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmm");
            var fileName = $"账单_{stamp}{(isExcel ? ".xlsx" : ".csv")}";
            var bytes = isExcel ? BillFileService.CreateXlsx(rows) : BillFileService.CreateCsv(rows);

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
            _ => (new DateTime(2000, 1, 1), now.Date.AddDays(1)),
        };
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
                    Tags = string.Join(",", tx.TagIds
                        .Select(id => tags.GetValueOrDefault(id))
                        .Where(n => !string.IsNullOrEmpty(n))),
                });
            }
        }

        return rows.OrderByDescending(r => r.Date).ToList();
    }
}
