using System.Collections.ObjectModel;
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

        var week = "日一二三四五六"[(int)tx.OccurredAt.DayOfWeek];
        DateText = $"{tx.OccurredAt:yyyy-MM-dd} 周{week} {tx.OccurredAt:HH:mm}";
        var hasNote = !string.IsNullOrWhiteSpace(tx.Note);
        NoteText = hasNote ? tx.Note : "";
        NoteDisplay = hasNote ? tx.Note! : "点击添加备注";
        NoteColor = hasNote ? Color.FromArgb("#2B2F2D") : Color.FromArgb("#7C8A84");
        CreatedAtText = tx.CreatedAt == default ? "" : tx.CreatedAt.ToString("yyyy-MM-dd HH:mm");

        LedgerName = ledger?.Name ?? "日常账本";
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
