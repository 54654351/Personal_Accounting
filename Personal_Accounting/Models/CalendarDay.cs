using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Personal_Accounting.Models;

/// <summary>
/// 日历格子数据。整月固定复用 42 个实例：翻月、切换选中日时只更新属性，
/// 由绑定刷新文字/颜色，不重建视图（避免每次切页都重新创建上百个控件）。
/// </summary>
public partial class CalendarDay : ObservableObject
{
    private static readonly Color SelectionBg = Color.FromArgb("#67B39F");
    private static readonly Color IncomeGreen = Color.FromArgb("#4E9B87");
    private static readonly Color ExpenseRed = Color.FromArgb("#E05555");

    private DateTime _date;
    private bool _inMonth;
    private bool _isFuture;
    private bool _isWeekend;
    private bool _isSelected;
    private bool _isVisible;

    private string _dayText = "";
    private string _subText = "";
    private string _incomeText = "";
    private string _expenseText = "";
    private bool _hasIncome;
    private bool _hasExpense;
    private bool _showLunar = true;

    /// <summary>格子对应的公历日期</summary>
    public DateTime Date => _date;

    /// <summary>是否属于当前展示的月份</summary>
    public bool InMonth => _inMonth;

    public string DayText { get => _dayText; private set => SetProperty(ref _dayText, value); }

    public string SubText { get => _subText; private set => SetProperty(ref _subText, value); }

    public string IncomeText { get => _incomeText; private set => SetProperty(ref _incomeText, value); }

    public string ExpenseText { get => _expenseText; private set => SetProperty(ref _expenseText, value); }

    /// <summary>有收入行（当天有任意记账时显示，无收入显示 +0）</summary>
    public bool HasIncome
    {
        get => _hasIncome;
        private set
        {
            if (SetProperty(ref _hasIncome, value)) OnPropertyChanged(nameof(IncomeColor));
        }
    }

    /// <summary>没有记账时显示农历/节气，有记账时让位给金额（与参考效果一致）</summary>
    public bool ShowLunar { get => _showLunar; private set => SetProperty(ref _showLunar, value); }

    public bool HasExpense
    {
        get => _hasExpense;
        private set
        {
            if (SetProperty(ref _hasExpense, value)) OnPropertyChanged(nameof(ExpenseColor));
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value)) NotifyColors();
        }
    }

    /// <summary>非本月格子不显示（与参考效果一致，首尾留白）</summary>
    public bool IsVisible { get => _isVisible; private set => SetProperty(ref _isVisible, value); }

    public Color BackgroundColor => IsSelected ? SelectionBg : Colors.Transparent;

    public Color DayColor =>
        IsSelected ? Colors.White
        : _isFuture ? FadedText
        : _isWeekend ? IncomeGreen
        : PrimaryText;

    public Color SubColor => IsSelected ? Color.FromArgb("#DDF0E9") : _isFuture ? FadedText : MutedText;

    public Color IncomeColor => IsSelected ? Color.FromArgb("#EAF8F2") : IncomeGreen;

    public Color ExpenseColor => IsSelected ? Color.FromArgb("#FFE4E4") : ExpenseRed;

    private static bool IsDarkTheme => Application.Current?.RequestedTheme == AppTheme.Dark;

    private static Color PrimaryText => Color.FromArgb(IsDarkTheme ? "#EAF2EE" : "#2B2F2D");

    private static Color MutedText => Color.FromArgb(IsDarkTheme ? "#7E8E88" : "#9AA5A1");

    /// <summary>未来日期（含未来周末）统一淡化，便于一眼区分</summary>
    private static Color FadedText => Color.FromArgb(IsDarkTheme ? "#5F6F69" : "#AEB5B1");

    /// <summary>用新的日期与统计数据刷新格子（不创建新对象）</summary>
    public void Update(DateTime date, bool inMonth, DateTime today, string subText, long incomeCents, long expenseCents)
    {
        _date = date;
        _inMonth = inMonth;
        _isFuture = date.Date > today;
        _isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        IsVisible = inMonth;

        var hasRecords = incomeCents > 0 || expenseCents > 0;
        DayText = date.Day.ToString();
        SubText = subText;
        ShowLunar = !hasRecords;
        HasIncome = hasRecords;
        HasExpense = expenseCents > 0;
        IncomeText = incomeCents > 0 ? "+" + ShortYuan(incomeCents) : "+0";
        ExpenseText = "-" + ShortYuan(expenseCents);

        NotifyColors();
    }

    /// <summary>主题切换后重刷颜色</summary>
    public void RefreshTheme() => NotifyColors();

    private void NotifyColors()
    {
        OnPropertyChanged(nameof(BackgroundColor));
        OnPropertyChanged(nameof(DayColor));
        OnPropertyChanged(nameof(SubColor));
        OnPropertyChanged(nameof(IncomeColor));
        OnPropertyChanged(nameof(ExpenseColor));
    }

    /// <summary>格子里的金额要短：不带千分位，过万用「万」</summary>
    private static string ShortYuan(long cents)
    {
        var yuan = cents / 100m;
        if (yuan >= 10000m)
            return (yuan / 10000m).ToString("0.#", CultureInfo.InvariantCulture) + "万";
        return yuan.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
