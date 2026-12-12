using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.PageModels;

public partial class StatsPageModel : ObservableObject
{
    private const string SummaryKey = "stats_summary_v1";
    private readonly LedgerContext _ledger;
    private readonly TransactionRepository _transactions;
    private readonly AccountRepository _accounts;
    private readonly BudgetRepository _budgets;
    private readonly CategoryRepository _categories;
    private readonly TagRepository _tags;
    private readonly AppSettings _settings;

    private DateTime _monthAnchor;
    private int _year;
    private bool _initializing = true;
    private CancellationTokenSource? _reloadCts;

    public StatsPageModel(LedgerContext ledger, TransactionRepository transactions, AccountRepository accounts,
        BudgetRepository budgets, CategoryRepository categories, TagRepository tags, AppSettings settings)
    {
        _ledger = ledger;
        _transactions = transactions;
        _accounts = accounts;
        _budgets = budgets;
        _categories = categories;
        _tags = tags;
        _settings = settings;

        var today = DateTime.Today;
        _monthAnchor = PeriodRules.MonthStart(today, _settings.BillMonthStart);
        _year = today.Year;
        CustomStart = today.AddDays(-29);
        CustomEnd = today;
        _initializing = false;

        var saved = Preferences.Get(SummaryKey, "");
        if (!string.IsNullOrWhiteSpace(saved)) SummaryText = saved;
    }

    [ObservableProperty] private int selectedTab;
    [ObservableProperty] private int selectedMetric;
    [ObservableProperty] private bool rollup = true;
    [ObservableProperty] private bool weekMode;
    [ObservableProperty] private bool showCategoryAmounts;
    [ObservableProperty] private bool filterSmallCategories;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(HasLoadError))] private string loadErrorText = "";

    public bool HasLoadError => !string.IsNullOrEmpty(LoadErrorText);

    [ObservableProperty] private string periodTitle = "";
    [ObservableProperty] private string expenseText = "0.00";
    [ObservableProperty] private string incomeText = "0.00";
    [ObservableProperty] private string balanceText = "0.00";
    [ObservableProperty] private string avgExpenseText = "0.00";
    [ObservableProperty] private string avgIncomeText = "0.00";
    [ObservableProperty] private string assetTotalText = "0.00";
    [ObservableProperty] private string budgetPercentText = "";
    [ObservableProperty] private string budgetTitle = "预算占比";
    [ObservableProperty] private bool hasBudget;
    [ObservableProperty] private DateTime customStart;
    [ObservableProperty] private DateTime customEnd;
    [ObservableProperty] private string summaryTitle = "本月总结";
    [ObservableProperty] private string summaryText = "点击填写本月总结";

    [ObservableProperty] private IList<double> barValues = new List<double>();
    [ObservableProperty] private IList<string> barLabels = new List<string>();
    [ObservableProperty] private bool showBarValueLabels;
    [ObservableProperty] private IList<double> trendValues = new List<double>();
    [ObservableProperty] private IList<string> trendLabels = new List<string>();
    [ObservableProperty] private bool hasTrend;

    public ObservableCollection<PeriodOption> Periods { get; } = new();
    public ObservableCollection<CategoryAmount> CategoryList { get; } = new();
    public ObservableCollection<DonutSegment> DonutSegments { get; } = new();
    public ObservableCollection<ReportRow> ReportRows { get; } = new();
    public ObservableCollection<DonutSegment> TagSegments { get; } = new();
    public ObservableCollection<TagTotal> TagList { get; } = new();

    public bool IsDailyTab => SelectedTab == 0;
    public bool IsMonthlyTab => SelectedTab == 1;
    public bool IsYearlyTab => SelectedTab == 2;
    public bool IsCustomTab => SelectedTab == 3;
    public bool ShowPeriodChips => IsMonthlyTab || IsYearlyTab;
    public bool ShowCustomRange => IsCustomTab;
    public bool ShowReport => IsMonthlyTab || IsYearlyTab;
    public bool ShowAssetTrend => !IsDailyTab && HasTrend;
    public bool ShowDailyExtra => IsDailyTab;
    public bool ShowTagDonut => !IsDailyTab;
    public bool ShowCategoryRank => !IsDailyTab;
    public bool UseLineChart => IsCustomTab;
    public bool IsReportEmpty => ShowReport && ReportRows.Count == 0;
    public bool HasCategoryDonut => DonutSegments.Count > 0;
    public bool HasTagDonut => TagSegments.Count > 0;

    public Color BarColor => SelectedMetric == 1 ? Color.FromArgb("#4E9B87") : Color.FromArgb("#E57C7C");

    partial void OnSelectedTabChanged(int value)
    {
        RaiseLayoutFlags();
        _ = RequestReloadAsync();
    }

    partial void OnSelectedMetricChanged(int value)
    {
        OnPropertyChanged(nameof(BarColor));
        _ = RequestReloadAsync();
    }

    partial void OnRollupChanged(bool value)
    {
        // 大类模式不做 1% 过滤（一级分类数量有限）；切到「全部」时默认开启过滤，用户可自行取消
        FilterSmallCategories = !value;
        _ = RequestReloadAsync();
    }

    partial void OnWeekModeChanged(bool value) => _ = RequestReloadAsync();

    partial void OnCustomStartChanged(DateTime value)
    {
        if (!_initializing) _ = RequestReloadAsync();
    }

    partial void OnCustomEndChanged(DateTime value)
    {
        if (!_initializing) _ = RequestReloadAsync();
    }

    partial void OnHasTrendChanged(bool value) => OnPropertyChanged(nameof(ShowAssetTrend));

    private void RaiseLayoutFlags()
    {
        OnPropertyChanged(nameof(IsDailyTab));
        OnPropertyChanged(nameof(IsMonthlyTab));
        OnPropertyChanged(nameof(IsYearlyTab));
        OnPropertyChanged(nameof(IsCustomTab));
        OnPropertyChanged(nameof(ShowPeriodChips));
        OnPropertyChanged(nameof(ShowCustomRange));
        OnPropertyChanged(nameof(ShowReport));
        OnPropertyChanged(nameof(ShowAssetTrend));
        OnPropertyChanged(nameof(ShowDailyExtra));
        OnPropertyChanged(nameof(ShowTagDonut));
        OnPropertyChanged(nameof(ShowCategoryRank));
        OnPropertyChanged(nameof(UseLineChart));
    }

    [RelayCommand]
    private void SelectTab(string? tab)
        => SelectedTab = tab switch { "month" => 1, "year" => 2, "custom" => 3, _ => 0 };

    [RelayCommand]
    private void SelectMetric(string? metric) => SelectedMetric = metric == "income" ? 1 : 0;

    [RelayCommand]
    private void SelectRollup(string? mode) => Rollup = mode != "all";

    [RelayCommand]
    private void ToggleWeekMode() => WeekMode = !WeekMode;

    [RelayCommand]
    private async Task SelectPeriodAsync(PeriodOption? option)
    {
        if (option == null) return;

        foreach (var p in Periods) p.IsSelected = ReferenceEquals(p, option);

        if (IsYearlyTab) _year = option.Anchor.Year;
        else _monthAnchor = new DateTime(option.Anchor.Year, option.Anchor.Month, 1);

        await RequestReloadAsync();
    }

    [RelayCommand]
    private Task LoadAsync() => RequestReloadAsync();

    [RelayCommand]
    private Task RetryAsync() => RequestReloadAsync();

    /// <summary>取消上一次刷新并做 200ms 防抖，避免快速切换时旧数据覆盖新数据。</summary>
    private async Task RequestReloadAsync()
    {
        _reloadCts?.Cancel();
        var cts = new CancellationTokenSource();
        _reloadCts = cts;
        try
        {
            await Task.Delay(200, cts.Token);
            await ReloadAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            // 被新的刷新取代，属正常情况。
        }
        finally
        {
            if (ReferenceEquals(_reloadCts, cts)) _reloadCts = null;
            cts.Dispose();
        }
    }

    [RelayCommand]
    private async Task OpenAssetsAsync() => await Shell.Current.GoToAsync("//assets");

    [RelayCommand]
    private static Task OpenBudgetAsync() => Shell.Current.GoToAsync("budget");

    [RelayCommand]
    private void ShowAllTags() => SelectedTab = 1;

    [RelayCommand]
    private async Task EditSummaryAsync()
    {
        var title = IsYearlyTab ? $"{_year}年总结" : IsMonthlyTab ? $"{_monthAnchor.Month}月总结" : "本期总结";
        var text = await Shell.Current.DisplayPromptAsync(title, "记录一下这段时间的收支心得", "保存", "取消", "写点什么…", initialValue: SummaryText == "点击填写本月总结" ? "" : SummaryText);
        if (text == null) return;

        SummaryText = string.IsNullOrWhiteSpace(text) ? "点击填写本月总结" : text.Trim();
        Preferences.Set(SummaryKey, SummaryText);
    }

    private async Task ReloadAsync(CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            if (!string.IsNullOrEmpty(LoadErrorText)) LoadErrorText = "";
            var ledgerId = await _ledger.EnsureValidAsync();
            var (start, end) = GetRange();

            BuildPeriods();
            PeriodTitle = BuildPeriodTitle(start, end);

            var (income, expense) = await _transactions.GetTotalsAsync(ledgerId, start, end);
            token.ThrowIfCancellationRequested();
            SetSummary(income, expense, start, end);

            var daily = await _transactions.GetDailyTotalsAsync(ledgerId, start, end);
            token.ThrowIfCancellationRequested();
            BuildChart(start, end, daily);

            await BuildCategoryAsync(ledgerId, start, end);
            token.ThrowIfCancellationRequested();
            BuildReport(start, end, daily);
            await BuildTagsAsync(ledgerId, start, end);
            await LoadAssetsAsync(ledgerId);
            token.ThrowIfCancellationRequested();

            if (!IsDailyTab)
            {
                var trend = await BuildAssetTrendAsync(ledgerId, start, end);
                TrendValues = trend.Values;
                TrendLabels = trend.Labels;
                HasTrend = trend.Values.Count > 1;
            }
            else
            {
                HasTrend = false;
                await LoadBudgetAsync(ledgerId, expense);
            }
        }
        catch (OperationCanceledException)
        {
            LoadErrorText = "";
        }
        catch (Exception ex)
        {
            LoadErrorText = "统计加载失败，点击重试";
            AppDiagnostics.Log("统计页刷新失败。", ex);
        }
    }

    private (DateTime Start, DateTime EndExclusive) GetRange()
    {
        var today = DateTime.Today;
        switch (SelectedTab)
        {
            case 1:
                return (_monthAnchor, _monthAnchor.AddMonths(1));
            case 2:
                return (new DateTime(_year, 1, 1), new DateTime(_year + 1, 1, 1));
            case 3:
                var s = CustomStart.Date;
                var e = CustomEnd.Date.AddDays(1);
                return e <= s ? (s, s.AddDays(1)) : (s, e);
            default:
                if (!WeekMode) return (today.AddDays(-6), today.AddDays(1));
                var weekStart = PeriodRules.WeekStart(today, _settings.WeekStart);
                return (weekStart, weekStart.AddDays(7));
        }
    }

    private string BuildPeriodTitle(DateTime start, DateTime end)
    {
        if (IsDailyTab) return WeekMode ? "本周统计" : "近7日统计";
        if (IsMonthlyTab) return $"{_monthAnchor.Year}年{_monthAnchor.Month}月";
        if (IsYearlyTab) return $"{_year}年";
        return $"{start:yyyy年M月d日} — {end.AddDays(-1):yyyy年M月d日}";
    }

    private void BuildPeriods()
    {
        if (IsDailyTab || IsCustomTab)
        {
            Periods.Clear();
            return;
        }

        var today = DateTime.Today;
        if (IsMonthlyTab)
        {
            var current = PeriodRules.MonthStart(today, _settings.BillMonthStart);
            if (Periods.Count == 6 && Periods[0].Anchor == current) return;

            Periods.Clear();
            for (var i = 0; i < 6; i++)
            {
                var anchor = PeriodRules.MonthStart(current.AddMonths(-i), _settings.BillMonthStart);
                Periods.Add(new PeriodOption
                {
                    Anchor = anchor,
                    Label = i == 0 ? "本月" : i == 1 ? "上月" : $"{anchor.Month}月",
                    IsSelected = anchor == _monthAnchor,
                });
            }
        }
        else
        {
            if (Periods.Count == 5 && Periods[0].Anchor.Year == today.Year) return;

            Periods.Clear();
            for (var i = 0; i < 5; i++)
            {
                var anchor = new DateTime(today.Year - i, 1, 1);
                Periods.Add(new PeriodOption
                {
                    Anchor = anchor,
                    Label = i == 0 ? "今年" : i == 1 ? "去年" : $"{anchor.Year}年",
                    IsSelected = anchor.Year == _year,
                });
            }
        }
    }

    private void SetSummary(long income, long expense, DateTime start, DateTime end)
    {
        ExpenseText = Money.Format(expense);
        IncomeText = Money.Format(income);
        BalanceText = Money.Format(income - expense);

        var spanEnd = end > DateTime.Today.AddDays(1) ? DateTime.Today.AddDays(1) : end;
        var days = Math.Max(1, (int)(spanEnd - start).TotalDays);
        AvgExpenseText = Money.Format(expense / days);
        AvgIncomeText = Money.Format(income / days);
    }

    private void BuildChart(DateTime start, DateTime end, Dictionary<DateTime, (long Income, long Expense)> daily)
    {
        var values = new List<double>();
        var labels = new List<string>();

        if (IsYearlyTab)
        {
            var income = new long[12];
            var expense = new long[12];
            foreach (var (date, total) in daily)
            {
                if (date.Year != _year) continue;
                income[date.Month - 1] += total.Income;
                expense[date.Month - 1] += total.Expense;
            }

            for (var m = 0; m < 12; m++)
            {
                values.Add(PickMetric(income[m], expense[m]) / 100.0);
                labels.Add($"{m + 1}月");
            }
            ShowBarValueLabels = true;
        }
        else
        {
            for (var date = start; date < end; date = date.AddDays(1))
            {
                daily.TryGetValue(date, out var total);
                values.Add(PickMetric(total.Income, total.Expense) / 100.0);
                labels.Add(IsDailyTab
                    ? (date == DateTime.Today ? "今天" : "周" + "日一二三四五六"[(int)date.DayOfWeek])
                    : IsMonthlyTab ? date.Day.ToString() : date.ToString("M/d"));
            }
            ShowBarValueLabels = IsDailyTab;
        }

        BarValues = values;
        BarLabels = labels;
    }

    private long PickMetric(long income, long expense) => SelectedMetric == 1 ? income : expense;

    private async Task BuildCategoryAsync(long ledgerId, DateTime start, DateTime end)
    {
        DonutSegments.Clear();
        CategoryList.Clear();

        if (Rollup)
        {
            // 大类：圆环与列表都显示全部一级分类，不截断、不聚合「其他」、不做 1% 过滤
            var list = await _transactions.GetCategoryTotalsAsync(ledgerId, start, end, TxType.Expense, true);
            foreach (var item in list)
            {
                CategoryList.Add(item);
                DonutSegments.Add(ToSegment(item));
            }
        }
        else
        {
            // 全部：圆环显示所有二级分类（标签含一级前缀）；列表按一级分类分组，
            // 先列一级汇总行，再缩进列其下各二级分类的占比与金额
            var leaves = await _transactions.GetCategoryTotalsAsync(ledgerId, start, end, TxType.Expense, false);
            var total = leaves.Sum(x => x.Amount);

            foreach (var leaf in leaves)
                DonutSegments.Add(ToSegment(leaf));

            var groups = new List<(string Name, long Amount, List<CategoryAmount> Children)>();
            var index = new Dictionary<string, int>();
            foreach (var leaf in leaves)
            {
                // 直接记在一级分类上的支出：ParentName 为空，自身即分组名
                var parent = string.IsNullOrEmpty(leaf.ParentName) ? leaf.Name : leaf.ParentName;
                if (!index.TryGetValue(parent, out var i))
                {
                    index[parent] = groups.Count;
                    groups.Add((parent, 0, new List<CategoryAmount>()));
                    i = groups.Count - 1;
                }
                var g = groups[i];
                groups[i] = (g.Name, g.Amount + leaf.Amount, g.Children);
                g.Children.Add(leaf);
            }

            foreach (var group in groups.OrderByDescending(g => g.Amount))
            {
                // 只有一个直属一级分类支出、没有二级拆分时，直接列一行，不重复出汇总头
                if (group.Children.Count == 1 && string.IsNullOrEmpty(group.Children[0].ParentName))
                {
                    CategoryList.Add(group.Children[0]);
                    continue;
                }

                CategoryList.Add(new CategoryAmount
                {
                    Name = group.Name,
                    Amount = group.Amount,
                    Percent = total > 0 ? group.Amount * 100.0 / total : 0,
                    Color = "#C5CDC9",
                    IsHeader = true,
                });
                foreach (var child in group.Children)
                {
                    child.Indent = true;
                    // 二级行去掉「一级-」前缀，层级关系由缩进表达
                    if (!string.IsNullOrEmpty(child.ParentName) &&
                        child.Name.StartsWith(child.ParentName + "-", StringComparison.Ordinal))
                        child.Name = child.Name[(child.ParentName.Length + 1)..];
                    CategoryList.Add(child);
                }
            }
        }

        OnPropertyChanged(nameof(HasCategoryDonut));
    }

    private static DonutSegment ToSegment(CategoryAmount item) => new()
    {
        Label = item.Name,
        Value = item.Amount,
        Color = string.IsNullOrEmpty(item.Color) ? "#67B39F" : item.Color,
        Percent = item.Percent,
    };

    private void BuildReport(DateTime start, DateTime end, Dictionary<DateTime, (long Income, long Expense)> daily)
    {
        ReportRows.Clear();
        SummaryTitle = IsYearlyTab ? $"{_year}年总结" : $"{_monthAnchor.Month}月总结";
        if (!ShowReport)
        {
            OnPropertyChanged(nameof(IsReportEmpty));
            return;
        }

        if (IsMonthlyTab)
        {
            foreach (var date in daily.Keys.OrderByDescending(d => d))
            {
                var total = daily[date];
                if (total.Income == 0 && total.Expense == 0) continue;
                ReportRows.Add(new ReportRow
                {
                    Label = date.ToString("MM-dd"),
                    Income = Money.Format(total.Income),
                    Expense = Money.Format(total.Expense),
                    Balance = Money.Format(total.Income - total.Expense),
                });
            }
        }
        else
        {
            var months = new (long Income, long Expense)[12];
            foreach (var (date, total) in daily)
            {
                if (date.Year != _year) continue;
                months[date.Month - 1].Income += total.Income;
                months[date.Month - 1].Expense += total.Expense;
            }

            for (var m = 11; m >= 0; m--)
            {
                var item = months[m];
                if (item.Income == 0 && item.Expense == 0) continue;
                ReportRows.Add(new ReportRow
                {
                    Label = $"{m + 1}月",
                    Income = Money.Format(item.Income),
                    Expense = Money.Format(item.Expense),
                    Balance = Money.Format(item.Income - item.Expense),
                });
            }
        }

        OnPropertyChanged(nameof(IsReportEmpty));
    }

    private async Task BuildTagsAsync(long ledgerId, DateTime start, DateTime end)
    {
        var s = IsDailyTab ? DateTime.Today.AddMonths(-1) : start;
        var e = IsDailyTab ? DateTime.Today.AddDays(1) : end;

        var totals = await _tags.GetTotalsAsync(ledgerId, s, e);
        TagList.Clear();
        TagSegments.Clear();

        var limit = IsDailyTab ? 3 : 8;
        foreach (var t in totals.Take(limit))
        {
            TagList.Add(new TagTotal
            {
                Name = t.Name,
                IncomeText = Money.Format(t.Income),
                ExpenseText = Money.Format(t.Expense),
            });
        }

        var expenseTags = totals.Where(t => t.Expense > 0).ToList();
        var total = expenseTags.Sum(t => t.Expense);
        foreach (var t in expenseTags.Take(5))
        {
            TagSegments.Add(new DonutSegment
            {
                Label = t.Name,
                Value = t.Expense,
                Color = TagColor(TagSegments.Count),
                Percent = total > 0 ? t.Expense * 100.0 / total : 0,
            });
        }

        var other = expenseTags.Skip(5).Sum(t => t.Expense);
        if (other > 0)
        {
            TagSegments.Add(new DonutSegment
            {
                Label = "其他",
                Value = other,
                Color = "#C5CDC9",
                Percent = total > 0 ? other * 100.0 / total : 0,
            });
        }

        OnPropertyChanged(nameof(HasTagDonut));
    }

    private static string TagColor(int index) =>
        index switch
        {
            0 => "#67B39F",
            1 => "#5B9BD5",
            2 => "#E5A64C",
            3 => "#E57C9C",
            _ => "#8B7BD8",
        };

    private async Task LoadAssetsAsync(long ledgerId)
    {
        var accounts = await _accounts.GetAllAsync(ledgerId);
        var total = accounts.Where(a => AccountKindInfo.CountsAsAsset(a.Kind) && a.IncludeInNetAssets).Sum(a => a.Balance);
        var payable = accounts.Where(a => a.Kind == AccountKind.Debt && a.SubType == "应付").Sum(a => a.Balance);
        AssetTotalText = Money.Format(total - payable);
    }

    private async Task LoadBudgetAsync(long ledgerId, long monthExpense)
    {
        var today = DateTime.Today;
        var amount = await _budgets.GetAsync(ledgerId, today.Year, today.Month);
        HasBudget = amount > 0;
        BudgetTitle = $"{today.Month}月预算";
        BudgetPercentText = amount > 0
            ? $"{Math.Min(999, monthExpense * 100 / amount)}%"
            : "未设置";
    }

    private async Task<(IList<double> Values, IList<string> Labels)> BuildAssetTrendAsync(
        long ledgerId, DateTime start, DateTime endExclusive)
    {
        var accounts = await _accounts.GetAllAsync(ledgerId);
        var total = accounts.Where(a => AccountKindInfo.CountsAsAsset(a.Kind) && a.IncludeInNetAssets).Sum(a => a.Balance);
        var payable = accounts.Where(a => a.Kind == AccountKind.Debt && a.SubType == "应付").Sum(a => a.Balance);
        var currentNet = total - payable;

        var today = DateTime.Today.AddDays(1);
        var rangeEnd = endExclusive > today ? today : endExclusive;
        var daily = await _transactions.GetDailyTotalsAsync(ledgerId, start, today);

        var dates = new List<DateTime>();
        for (var date = start; date < rangeEnd; date = date.AddDays(1)) dates.Add(date);

        var sumAfter = 0.0;
        for (var date = rangeEnd; date < today; date = date.AddDays(1))
        {
            if (daily.TryGetValue(date, out var later))
                sumAfter += (later.Income - later.Expense) / 100.0;
        }

        var values = new double[dates.Count];
        for (var i = dates.Count - 1; i >= 0; i--)
        {
            values[i] = currentNet / 100.0 - sumAfter;
            if (daily.TryGetValue(dates[i], out var dayTotal))
                sumAfter += (dayTotal.Income - dayTotal.Expense) / 100.0;
        }

        var labels = new List<string>();
        var step = Math.Max(1, dates.Count / 6);
        for (var i = 0; i < dates.Count; i++)
            labels.Add(i % step == 0 ? dates[i].ToString("M/d") : "");

        return (values, labels);
    }
}

/// <summary>统计期间选项（月份/年份切换）</summary>
public partial class PeriodOption : ObservableObject
{
    public string Label { get; init; } = "";
    public DateTime Anchor { get; init; }
    [ObservableProperty] private bool isSelected;
}

/// <summary>报表统计行</summary>
public class ReportRow
{
    public string Label { get; init; } = "";
    public string Income { get; init; } = "0.00";
    public string Expense { get; init; } = "0.00";
    public string Balance { get; init; } = "0.00";
}

/// <summary>标签数据行</summary>
public class TagTotal
{
    public string Name { get; init; } = "";
    public string IncomeText { get; init; } = "0.00";
    public string ExpenseText { get; init; } = "0.00";
}
