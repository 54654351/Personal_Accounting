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

    // 上次加载时的数据版本 / 月份 / 选中日：都没变就直接返回，切 Tab 不再做任何数据库或布局工作
    private bool _loaded;
    private int _loadedTxVersion = int.MinValue;
    private int _loadedCategoryVersion = int.MinValue;
    private int _loadedUiVersion = int.MinValue;
    private DateTime _loadedAnchor = DateTime.MinValue;
    private DateTime _loadedSelected = DateTime.MinValue;

    // 连续点日期时，只让最后一次查询结果落地，避免旧结果覆盖新结果
    private int _dayLoadToken;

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

        _days = new CalendarDay[42];
        for (var i = 0; i < _days.Length; i++) _days[i] = new CalendarDay();
    }

    [ObservableProperty] private string monthTitle = "";
    [ObservableProperty] private string lunarText = "";
    [ObservableProperty] private string incomeSummaryText = "收 0.00";
    [ObservableProperty] private string expenseSummaryText = "支 0.00";
    [ObservableProperty] private string balanceSummaryText = "余 0.00";
    [ObservableProperty] private bool hasDayRecords;

    /// <summary>当前显示的年月（供年月选择器定位）</summary>
    public int AnchorYear => _anchor.Year;
    public int AnchorMonth => _anchor.Month;

    private readonly CalendarDay[] _days;

    /// <summary>固定 42 个格子实例，页面只绑定一次，之后全部就地更新</summary>
    public IReadOnlyList<CalendarDay> Days => _days;

    /// <summary>选中日的明细；整体赋值只触发一次界面刷新</summary>
    [ObservableProperty] private IReadOnlyList<TransactionItem> dayItems = Array.Empty<TransactionItem>();

    public async Task LoadAsync()
    {
        var txVersion = TransactionRepository.DataVersion;
        var categoryVersion = CategoryRepository.DataVersion;
        var uiVersion = AppSettings.UiVersion;

        var monthStale = !_loaded || _anchor != _loadedAnchor || txVersion != _loadedTxVersion;
        // 字号 / 备注优先等显示偏好变化后，选中日明细需要按新偏好重建
        var dayStale = !_loaded || _selected != _loadedSelected || categoryVersion != _loadedCategoryVersion
            || uiVersion != _loadedUiVersion;

        // 热路径：数据没变、月份没变、选中日没变 —— 直接返回
        if (!monthStale && !dayStale) return;

        var ledgerId = await _ledger.EnsureValidAsync();
        if (monthStale) await ApplyMonthAsync(ledgerId);
        ApplySelection();
        if (monthStale || dayStale) await ApplyDayAsync(ledgerId);

        MarkLoaded(txVersion, categoryVersion, uiVersion);
    }

    [RelayCommand]
    private Task PrevMonthAsync() => GoMonthAsync(-1);

    [RelayCommand]
    private Task NextMonthAsync() => GoMonthAsync(1);

    [RelayCommand]
    private Task GoTodayAsync()
    {
        var today = DateTime.Today;
        _anchor = new DateTime(today.Year, today.Month, 1);
        _selected = today;
        return LoadAsync();
    }

    /// <summary>跳到指定年月：当月就选今天，其他月选 1 号</summary>
    public Task GoToMonthAsync(int year, int month)
    {
        var first = new DateTime(year, month, 1);
        var today = DateTime.Today;
        _anchor = first;
        _selected = today.Year == year && today.Month == month ? today : first;
        return LoadAsync();
    }

    /// <summary>选中某一天，并把该天的明细展示出来</summary>
    public async Task SelectDayAsync(CalendarDay day)
    {
        if (day.Date == DateTime.MinValue || day.Date == _selected) return;

        var monthChanged = day.Date.Year != _anchor.Year || day.Date.Month != _anchor.Month;
        _selected = day.Date.Date;
        if (monthChanged) _anchor = new DateTime(_selected.Year, _selected.Month, 1);

        // 先落选中态，手感即时；明细随后补上
        if (!monthChanged) ApplySelection();

        var ledgerId = await _ledger.EnsureValidAsync();
        if (monthChanged) await ApplyMonthAsync(ledgerId);
        ApplySelection();
        await ApplyDayAsync(ledgerId);

        MarkLoaded(TransactionRepository.DataVersion, CategoryRepository.DataVersion, AppSettings.UiVersion);
    }

    /// <summary>主题切换后重刷格子颜色</summary>
    public void RefreshTheme()
    {
        foreach (var day in _days) day.RefreshTheme();
    }

    private async Task GoMonthAsync(int offset)
    {
        _anchor = _anchor.AddMonths(offset);
        _selected = _anchor;
        await LoadAsync();
    }

    private async Task ApplyMonthAsync(long ledgerId)
    {
        MonthTitle = $"{_anchor.Year}年{_anchor.Month}月";

        var first = new DateTime(_anchor.Year, _anchor.Month, 1);
        var offset = (int)first.DayOfWeek; // 周日为一周首日
        var start = first.AddDays(-offset);
        var today = DateTime.Today;
        var totals = await _transactions.GetDailyTotalsAsync(ledgerId, start, start.AddDays(42));

        for (var i = 0; i < _days.Length; i++)
        {
            var date = start.AddDays(i);
            totals.TryGetValue(date.Date, out var total);
            _days[i].Update(
                date,
                date.Month == _anchor.Month && date.Year == _anchor.Year,
                today,
                LunarHelper.GetShortLunarText(date),
                total.Income,
                total.Expense);
        }
    }

    private void ApplySelection()
    {
        foreach (var day in _days)
            day.IsSelected = day.Date.Date == _selected.Date;
    }

    private async Task ApplyDayAsync(long ledgerId)
    {
        var token = ++_dayLoadToken;
        LunarText = LunarHelper.GetShortLunarText(_selected);

        var list = await _transactions.GetByDateAsync(ledgerId, _selected);
        var categories = await _categories.GetAllAsync();
        var accounts = await _accounts.GetAllAsync(ledgerId);

        long income = 0, expense = 0;
        var items = new List<TransactionItem>(list.Count);
        foreach (var tx in list)
        {
            // 当天汇总按「不计入收支」口径剔除，明细条目仍完整展示
            if (!tx.ExcludeFromIncome)
            {
                if (tx.Type == TxType.Income) income += tx.Amount;
                else if (tx.Type == TxType.Expense) expense += tx.Amount;
            }

            // 字号 / 备注优先 / 副行显隐由 RecordMapper 统一按显示偏好处理
            items.Add(RecordMapper.ToItem(tx, categories, accounts));
        }

        // 期间又点了别的日期，丢弃这次结果
        if (token != _dayLoadToken) return;

        DayItems = items;
        IncomeSummaryText = "收 " + Money.Format(income);
        ExpenseSummaryText = "支 " + Money.Format(expense);
        var balance = income - expense;
        BalanceSummaryText = "余 " + (balance < 0 ? "-" : "") + Money.Format(Math.Abs(balance));
        HasDayRecords = items.Count > 0;
    }

    private void MarkLoaded(int txVersion, int categoryVersion, int uiVersion)
    {
        _loaded = true;
        _loadedTxVersion = txVersion;
        _loadedCategoryVersion = categoryVersion;
        _loadedUiVersion = uiVersion;
        _loadedAnchor = _anchor;
        _loadedSelected = _selected;
    }
}
