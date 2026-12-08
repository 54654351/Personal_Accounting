using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.PageModels;

public partial class CalendarPageModel : ObservableObject
{
    private readonly LedgerContext _ledger;
    private readonly TransactionRepository _transactions;
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;

    private DateTime _anchor;
    private DateTime _selected;

    // 上次加载时的数据版本与月份：两者都没变就不重建月份，避免每次切页都刷新 42 个格子
    private int _loadedVersion = int.MinValue;
    private DateTime _loadedAnchor = DateTime.MinValue;

    public CalendarPageModel(LedgerContext ledger, TransactionRepository transactions,
        CategoryRepository categories, AccountRepository accounts)
    {
        _ledger = ledger;
        _transactions = transactions;
        _categories = categories;
        _accounts = accounts;

        var today = DateTime.Today;
        _anchor = new DateTime(today.Year, today.Month, 1);
        _selected = today;
    }

    [ObservableProperty] private string monthTitle = "";
    [ObservableProperty] private string selectedDateText = "";
    [ObservableProperty] private string dayIncomeText = "";
    [ObservableProperty] private string dayExpenseText = "";
    [ObservableProperty] private bool hasDayIncome;
    [ObservableProperty] private bool hasDayExpense;
    [ObservableProperty] private bool hasDayRecords;

    /// <summary>整月格子；整体赋值只触发一次集合刷新。</summary>
    [ObservableProperty] private IReadOnlyList<CalendarDay> days = Array.Empty<CalendarDay>();

    public ObservableCollection<TransactionItem> DayItems { get; } = new();

    public async Task LoadAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        var version = TransactionRepository.DataVersion;

        if (version != _loadedVersion || _anchor != _loadedAnchor)
            await BuildMonthAsync(ledgerId);

        await LoadDayAsync(ledgerId);

        _loadedVersion = version;
        _loadedAnchor = _anchor;
    }

    [RelayCommand]
    private Task PrevMonthAsync()
    {
        _anchor = _anchor.AddMonths(-1);
        _selected = _anchor;
        return LoadAsync();
    }

    [RelayCommand]
    private Task NextMonthAsync()
    {
        _anchor = _anchor.AddMonths(1);
        _selected = _anchor;
        return LoadAsync();
    }

    public async Task SelectDayAsync(CalendarDay day)
    {
        var monthChanged = !day.InMonth;
        if (monthChanged) _anchor = new DateTime(day.Date.Year, day.Date.Month, 1);

        _selected = day.Date;

        // 选中态只需切换两个格子的背景，不必重建整月
        foreach (var item in Days)
            item.IsSelected = item.Date.Date == _selected.Date;

        var ledgerId = await _ledger.EnsureValidAsync();
        if (monthChanged) await BuildMonthAsync(ledgerId);

        await LoadDayAsync(ledgerId);
    }

    private async Task BuildMonthAsync(long ledgerId)
    {
        MonthTitle = $"{_anchor.Year}年{_anchor.Month}月";

        var first = new DateTime(_anchor.Year, _anchor.Month, 1);
        var offset = ((int)first.DayOfWeek + 6) % 7;
        var start = first.AddDays(-offset);
        var totals = await _transactions.GetDailyTotalsAsync(ledgerId, start, start.AddDays(42));

        var list = new List<CalendarDay>(42);
        for (var i = 0; i < 42; i++)
        {
            var date = start.AddDays(i);
            totals.TryGetValue(date, out var total);
            list.Add(new CalendarDay
            {
                Date = date,
                DayText = date.Day.ToString(),
                SubText = LunarHelper.GetShortLunarText(date),
                InMonth = date.Month == _anchor.Month,
                IsToday = date.Date == DateTime.Today,
                IsSelected = date.Date == _selected.Date,
                HasExpense = total.Expense > 0,
                HasIncome = total.Income > 0,
                ExpenseText = total.Expense > 0 ? "-" + ShortYuan(total.Expense) : "",
                IncomeText = total.Income > 0 ? "+" + ShortYuan(total.Income) : "",
            });
        }

        Days = list;
    }

    private async Task LoadDayAsync(long ledgerId)
    {
        var week = "日一二三四五六"[(int)_selected.DayOfWeek];
        SelectedDateText = $"{_selected:MM月dd日} 周{week}";

        var list = await _transactions.GetByDateAsync(ledgerId, _selected);
        var categories = await _categories.GetAllAsync();
        var accounts = await _accounts.GetAllAsync(ledgerId);

        DayItems.Clear();
        foreach (var tx in list)
            DayItems.Add(RecordMapper.ToItem(tx, categories, accounts));

        long income = 0, expense = 0;
        foreach (var tx in list)
        {
            if (tx.Type == TxType.Income) income += tx.Amount;
            else if (tx.Type == TxType.Expense) expense += tx.Amount;
        }

        HasDayIncome = income > 0;
        HasDayExpense = expense > 0;
        DayIncomeText = income > 0 ? "+" + Money.Format(income) : "";
        DayExpenseText = expense > 0 ? "-" + Money.Format(expense) : "";
        HasDayRecords = DayItems.Count > 0;
    }

    private static string ShortYuan(long cents) =>
        (cents / 100m).ToString("0.##", CultureInfo.InvariantCulture);
}
