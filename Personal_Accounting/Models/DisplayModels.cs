using CommunityToolkit.Mvvm.ComponentModel;

namespace Personal_Accounting.Models;

/// <summary>流水列表中的单条账单</summary>
public class TransactionItem
{
    public long Id { get; set; }
    public long CategoryId { get; set; }
    public string Icon { get; set; } = "🧾";
    public string Title { get; set; } = "";
    public string Note { get; set; } = "";
    public string AmountText { get; set; } = "";
    public bool IsExpense { get; set; }
    public bool ShowNote { get; set; }
    public DateTime Date { get; set; }
    public string TimeText { get; set; } = "";

    /// <summary>受「更多设置 → 字体大小」控制，绑定在列表主行 / 副行上</summary>
    public double TitleFontSize { get; set; } = 14;
    public double NoteFontSize { get; set; } = 11;
}

/// <summary>按天分组的流水</summary>
public class DayGroup : List<TransactionItem>
{
    public DayGroup(DateTime date, IEnumerable<TransactionItem> items, long income, long expense)
        : base(items)
    {
        Date = date;
        Income = income;
        Expense = expense;
        HeaderText = BuildHeader(date);
        IncomeText = "收 " + Money.Format(income);
        ExpenseText = "支 " + Money.Format(expense);
    }

    public DateTime Date { get; }
    public long Income { get; }
    public long Expense { get; }
    public string HeaderText { get; }
    public string IncomeText { get; }
    public string ExpenseText { get; }

    private static string BuildHeader(DateTime date)
    {
        var today = DateTime.Today;
        var week = "日一二三四五六"[(int)date.DayOfWeek];
        if (date.Date == today) return $"今天 周{week}";
        if (date.Date == today.AddDays(-1)) return $"昨天 周{week}";
        if (date.Date == today.AddDays(-2)) return $"前天 周{week}";
        // 跨年份时补上年份，避免往年记录与今年混淆
        if (date.Year != today.Year) return $"{date:yyyy年MM月dd日} 周{week}";
        return $"{date:MM月dd日} 周{week}";
    }
}

/// <summary>分类占比数据</summary>
public class CategoryAmount
{
    public long CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "🧾";
    public string Color { get; set; } = "#67B39F";
    public long Amount { get; set; }
    public double Percent { get; set; }

    /// <summary>非汇总查询时所属一级分类名（二级分类行用）</summary>
    public string ParentName { get; set; } = "";
    /// <summary>「全部」模式列表中的一级分类汇总行</summary>
    public bool IsHeader { get; set; }
    /// <summary>列表中的二级分类行：缩进显示</summary>
    public bool Indent { get; set; }

    public string AmountText => Money.Format(Amount);
    public string PercentText => Percent.ToString("0.0") + "%";
    public Microsoft.Maui.Graphics.Color ColorValue =>
        Microsoft.Maui.Graphics.Color.FromArgb(string.IsNullOrEmpty(Color) ? "#67B39F" : Color);
}

/// <summary>环形图切片</summary>
public class DonutSegment
{
    public string Label { get; set; } = "";
    public double Value { get; set; }
    public string Color { get; set; } = "#67B39F";
    public double Percent { get; set; }
    public string PercentText => Percent.ToString("0.0") + "%";
    public Microsoft.Maui.Graphics.Color ColorValue =>
        Microsoft.Maui.Graphics.Color.FromArgb(string.IsNullOrEmpty(Color) ? "#67B39F" : Color);
}

/// <summary>账户列表项</summary>
public class AccountListItem
{
    public Account Account { get; set; } = new();
    public string Icon { get; set; } = "🪙";
    public string Name { get; set; } = "";
    public string KindText { get; set; } = "";
    public string BalanceText { get; set; } = "";
    public bool IsNegative { get; set; }
    public long GroupId { get; set; }
    /// <summary>排序模式下显示上下移动按钮</summary>
    public bool IsSortMode { get; set; }
    /// <summary>是否已隐藏（资产隐藏页）</summary>
    public bool IsHidden { get; set; }
    /// <summary>隐藏状态文案</summary>
    public string StatusText { get; set; } = "";
}

/// <summary>资产页里的账户分组</summary>
public class AccountGroupView
{
    public long GroupId { get; set; }
    public string Name { get; set; } = "";
    public string TotalText { get; set; } = "";
    public bool IsSortMode { get; set; }
    public System.Collections.ObjectModel.ObservableCollection<AccountListItem> Accounts { get; } = new();
}

/// <summary>总资产 / 负资产的金额构成条目</summary>
public class BreakdownItem
{
    public string Name { get; set; } = "";
    public string AmountText { get; set; } = "";
}

/// <summary>账户详情里的最近流水行</summary>
public class AccountTxItem
{
    public string Title { get; set; } = "";
    public string DateText { get; set; } = "";
    public string AmountText { get; set; } = "";
    public bool IsIncome { get; set; }
}

/// <summary>选择用的分类项</summary>
public partial class CategoryOption : ObservableObject
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Color { get; set; } = "#67B39F";
    public long ParentId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BackgroundColor), nameof(TextColor))]
    private bool isSelected;

    public Microsoft.Maui.Graphics.Color BackgroundColor => IsSelected
        ? Microsoft.Maui.Graphics.Color.FromArgb("#67B39F")
        : Microsoft.Maui.Graphics.Color.FromArgb("#F2F5F3");

    public Microsoft.Maui.Graphics.Color TextColor => IsSelected
        ? Colors.White
        : Microsoft.Maui.Graphics.Color.FromArgb("#3C4340");
}

public partial class AccountOption : ObservableObject
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BackgroundColor), nameof(TextColor))]
    private bool isSelected;

    public Microsoft.Maui.Graphics.Color BackgroundColor => IsSelected
        ? Microsoft.Maui.Graphics.Color.FromArgb("#67B39F")
        : Microsoft.Maui.Graphics.Color.FromArgb("#F2F5F3");

    public Microsoft.Maui.Graphics.Color TextColor => IsSelected
        ? Colors.White
        : Microsoft.Maui.Graphics.Color.FromArgb("#3C4340");
}
