using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.PageModels;

[QueryProperty(nameof(Id), "id")]
public partial class BillDetailPageModel : ObservableObject
{
    private readonly TransactionRepository _transactions;
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;
    private readonly LedgerContext _ledger;
    private readonly AppSettings _settings;

    /// <summary>开关写入串行化：两个开关连续切换时合并为一次落库，避免互相覆盖。</summary>
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    /// <summary>LoadAsync 填充开关时不要触发保存。</summary>
    private bool _loading;

    public BillDetailPageModel(TransactionRepository transactions, CategoryRepository categories,
        AccountRepository accounts, LedgerContext ledger, AppSettings settings)
    {
        _transactions = transactions;
        _categories = categories;
        _accounts = accounts;
        _ledger = ledger;
        _settings = settings;
    }

    public long Id { get; set; }

    /// <summary>当前账单发生时间，供详情页日历弹窗定位（不绑定界面）。</summary>
    public DateTime OccurredAt { get; private set; }

    [ObservableProperty] private string categoryIcon = "🧾";
    [ObservableProperty] private Color categoryColor = Color.FromArgb("#67B39F");
    [ObservableProperty] private string categoryFullName = "";
    [ObservableProperty] private string amountText = "";
    [ObservableProperty] private Color amountColor = Color.FromArgb("#2B2F2D");
    [ObservableProperty] private string dateText = "";
    [ObservableProperty] private string noteText = "";
    [ObservableProperty] private string noteDisplay = "点击添加备注";
    [ObservableProperty] private Color noteColor = Color.FromArgb("#7C8A84");
    [ObservableProperty] private string ledgerName = "";
    [ObservableProperty] private string createdAtText = "";
    [ObservableProperty] private string recordMethod = "手动记账";

    /// <summary>多币种原币金额（如「USD 12.34 ≈ ¥88.85」）；人民币账单为空。</summary>
    [ObservableProperty] private string originalText = "";
    public bool HasOriginal => !string.IsNullOrEmpty(OriginalText);
    partial void OnOriginalTextChanged(string value) => OnPropertyChanged(nameof(HasOriginal));

    /// <summary>不计入收支：仍在列表显示，但不进入收支/结余/统计，仍计入预算。</summary>
    [ObservableProperty] private bool excludeFromIncome;
    /// <summary>不计入预算：仍在列表与收支统计显示，但不占用当月预算。</summary>
    [ObservableProperty] private bool excludeFromBudget;

    public bool HasExcludeIncomeTag => ExcludeFromIncome;
    public bool HasExcludeBudgetTag => ExcludeFromBudget;
    public bool HasAnyExclusionTag => ExcludeFromIncome || ExcludeFromBudget;

    partial void OnExcludeFromIncomeChanged(bool value)
    {
        OnPropertyChanged(nameof(HasExcludeIncomeTag));
        OnPropertyChanged(nameof(HasAnyExclusionTag));
        if (!_loading) _ = PersistExclusionsAsync();
    }

    partial void OnExcludeFromBudgetChanged(bool value)
    {
        OnPropertyChanged(nameof(HasExcludeBudgetTag));
        OnPropertyChanged(nameof(HasAnyExclusionTag));
        if (!_loading) _ = PersistExclusionsAsync();
    }

    /// <summary>每次页面显示时加载（返回编辑页后也会刷新）</summary>
    public async Task LoadAsync()
    {
        if (Id <= 0) return;

        var tx = await _transactions.GetByIdAsync(Id);
        if (tx == null)
        {
            await Shell.Current.DisplayAlert("提示", "该账单不存在或已被删除", "好");
            await Shell.Current.GoToAsync("..");
            return;
        }

        var categories = await _categories.GetAllAsync();
        var ledger = await _ledger.GetCurrentAsync();
        var accounts = await _accounts.GetAllAsync(ledger?.Id ?? 0);

        var category = RecordMapper.Find(tx.CategoryId, categories);
        CategoryFullName = RecordMapper.CategoryTitle(tx.CategoryId, categories);
        CategoryIcon = string.IsNullOrEmpty(category?.Icon) ? "🧾" : category!.Icon;
        CategoryColor = Color.FromArgb(string.IsNullOrEmpty(category?.Color) ? "#67B39F" : category!.Color);

        var isExpense = tx.Type == TxType.Expense;
        AmountText = Money.FormatSigned(tx.Amount, isExpense);
        OriginalText = !string.IsNullOrEmpty(tx.Currency) && tx.OriginalAmount > 0 && _settings.ShowExchangeRate
            ? $"{CurrencyService.FormatOriginal(tx.Currency, tx.OriginalAmount)} ≈ ¥{Money.Format(tx.Amount)}"
            : "";
        AmountColor = isExpense
            ? Color.FromArgb(AmountColors.Expense(_settings.AmountColorMode))
            : (tx.Type == TxType.Income
                ? Color.FromArgb(AmountColors.Income(_settings.AmountColorMode))
                : Color.FromArgb("#2B2F2D"));

        if (tx.Type == TxType.Transfer)
        {
            var from = accounts.FirstOrDefault(a => a.Id == tx.AccountId)?.Name ?? "账户";
            var to = accounts.FirstOrDefault(a => a.Id == tx.ToAccountId)?.Name ?? "账户";
            CategoryFullName = $"转账：{from} → {to}";
            CategoryIcon = "🔁";
        }

        OccurredAt = tx.OccurredAt;
        DateText = FormatDate(tx.OccurredAt);
        var hasNote = !string.IsNullOrWhiteSpace(tx.Note);
        NoteText = hasNote ? tx.Note : "";
        NoteDisplay = hasNote ? tx.Note! : "点击添加备注";
        NoteColor = hasNote ? Color.FromArgb("#2B2F2D") : Color.FromArgb("#7C8A84");
        CreatedAtText = tx.CreatedAt == default ? "" : FormatDate(tx.CreatedAt);

        LedgerName = ledger?.Name ?? "日常账本";

        // 两个开关从账单实体回填；_loading 抑制回写
        _loading = true;
        ExcludeFromIncome = tx.ExcludeFromIncome;
        ExcludeFromBudget = tx.ExcludeFromBudget;
        _loading = false;
        OnPropertyChanged(nameof(HasExcludeIncomeTag));
        OnPropertyChanged(nameof(HasExcludeBudgetTag));
        OnPropertyChanged(nameof(HasAnyExclusionTag));
    }

    private static string FormatDate(DateTime d) => $"{d.Year}年{d.Month}月{d.Day}日 {d:HH:mm}";

    /// <summary>日历弹窗确定后更新账单日期（保留用户选的时:分），立即落库并刷新本页。</summary>
    public async Task SetOccurredAtAsync(DateTime value)
    {
        if (Id <= 0) return;
        var tx = await _transactions.GetByIdAsync(Id);
        if (tx == null) return;
        tx.OccurredAt = value;
        await _transactions.UpdateAsync(tx);
        OccurredAt = value;
        DateText = FormatDate(value);
    }

    private async Task PersistExclusionsAsync()
    {
        if (Id <= 0) return;
        await _saveGate.WaitAsync();
        try
        {
            var tx = await _transactions.GetByIdAsync(Id);
            if (tx == null) return;
            tx.ExcludeFromIncome = ExcludeFromIncome;
            tx.ExcludeFromBudget = ExcludeFromBudget;
            await _transactions.UpdateAsync(tx);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("保存「不计入收支/预算」标记失败", ex);
        }
        finally
        {
            _saveGate.Release();
        }
    }

    [RelayCommand]
    private async Task Back() => await Shell.Current.GoToAsync("..");

    [RelayCommand]
    private async Task Edit()
    {
        if (Id > 0)
            await Shell.Current.GoToAsync($"record?id={Id}");
    }

    [RelayCommand]
    private async Task Refund()
    {
        await Shell.Current.DisplayAlert("退款", "退款功能尚未开放，敬请期待", "好");
    }

    [RelayCommand]
    private async Task More()
    {
        var action = await Shell.Current.DisplayActionSheet("更多操作", "取消", null, "删除这条记录");
        if (action == "删除这条记录")
        {
            var confirm = await Shell.Current.DisplayAlert("删除", "确定删除这条账单吗？", "删除", "取消");
            if (!confirm) return;
            await _transactions.DeleteAsync(Id);
            await Shell.Current.GoToAsync("..");
        }
    }

    [RelayCommand]
    private async Task ComingSoon(string name)
    {
        await Shell.Current.DisplayAlert(name, "该功能尚未开放，敬请期待", "好");
    }
}
