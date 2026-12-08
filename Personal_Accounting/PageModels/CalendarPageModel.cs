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

    public ObservableCollection<CalendarDay> Days { get; } = new();
    public ObservableCollection<TransactionItem> DayItems { get; } = new();

    public async Task LoadAsync()
    {
        await BuildMonthAsync();
        await LoadDayAsync();
    }

    [RelayCommand]
    private async Task PrevMonthAsync()
    {
        _anchor = _anchor.AddMonths(-1);
        _selected = _anchor;
        await BuildMonthAsync();
        await LoadDayAsync();
    }

    [RelayCommand]
    private async Task NextMonthAsync()
    {
        _anchor = _anchor.AddMonths(1);
        _selected = _anchor;
        await BuildMonthAsync();
        await LoadDayAsync();
    }

    public async Task SelectDayAsync(CalendarDay day)
    {
        if (!day.InMonth)
        {
            _anchor = new DateTime(day.Date.Year, day.Date.Month, 1);
        }

        _selected = day.Date;
        foreach (var item in Days)
            item.IsSelected = item.Date.Date == _selected.Date;

        if (!day.InMonth)
        {
            await BuildMonthAsync();
        }

        await LoadDayAsync();
    }

    private async Task BuildMonthAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        MonthTitle = $"{_anchor.Year}年{_anchor.Month}月";

        var first = new DateTime(_anchor.Year, _anchor.Month, 1);
        var offset = ((int)first.DayOfWeek + 6) % 7;
        var start = first.AddDays(-offset);
        var totals = await _transactions.GetDailyTotalsAsync(ledgerId, start, start.AddDays(42));

        Days.Clear();
        for (var i = 0; i < 42; i++)
        {
            var date = start.AddDays(i);
            totals.TryGetValue(date, out var total);
            Days.Add(new CalendarDay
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
    }

    private async Task LoadDayAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        var week = "日一二三四五六"[(int)_selected.DayOfWeek];
        SelectedDateText = $"{_selected:MM月dd日} 周{week}";

        var list = await _transactions.GetByDateAsync(ledgerId, _selected);
        var categories = await _categories.GetAllAsync();
        var accounts = await _accounts.GetAllAsync(ledgerId);

        DayItems.Clear();
        foreach (var tx in list)
            DayItems.Add(RecordMapper.ToItem(tx, categories, accounts));

        var income = list.Where(t => t.Type == TxType.Income).Sum(t => t.Amount);
        var expense = list.Where(t => t.Type == TxType.Expense).Sum(t => t.Amount);
        HasDayIncome = income > 0;
        HasDayExpense = expense > 0;
        DayIncomeText = income > 0 ? "+" + Money.Format(income) : "";
        DayExpenseText = expense > 0 ? "-" + Money.Format(expense) : "";
        HasDayRecords = DayItems.Count > 0;
    }

    private static string ShortYuan(long cents) =>
        (cents / 100m).ToString("0.##", CultureInfo.InvariantCulture);
}
