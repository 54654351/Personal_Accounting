namespace Personal_Accounting.Models;

public class Ledger
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsDefault { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Account
{
    public long Id { get; set; }
    public long LedgerId { get; set; }
    public string Name { get; set; } = "";
    public AccountKind Kind { get; set; }
    /// <summary>债务的「应付/应收」</summary>
    public string SubType { get; set; } = "";
    /// <summary>当前余额（分）</summary>
    public long Balance { get; set; }
    /// <summary>理财本金（分），用于计算盈亏</summary>
    public long Principal { get; set; }
    /// <summary>报销的已报金额（分）</summary>
    public long SettledAmount { get; set; }
    public string Icon { get; set; } = "";
    public string Note { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IncludeInNetAssets { get; set; } = true;
    public bool IsHidden { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Category
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public long ParentId { get; set; }
    public string Icon { get; set; } = "";
    /// <summary>深色主题下的替代图标（为空时使用 Icon）</summary>
    public string DarkIcon { get; set; } = "";
    public string Color { get; set; } = "#67B39F";
    public TxType Type { get; set; }
    public int SortOrder { get; set; }
    public bool IsPreset { get; set; } = true;
    /// <summary>若大于 0，则分类仅在该账本显示</summary>
    public long OnlyLedgerId { get; set; }

    public bool IsParent => ParentId == 0;
}

public class Tag
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
}

public class Transaction
{
    public long Id { get; set; }
    public long LedgerId { get; set; }
    public TxType Type { get; set; }
    /// <summary>金额（分，始终为正数）</summary>
    public long Amount { get; set; }
    public long CategoryId { get; set; }
    public long AccountId { get; set; }
    public long ToAccountId { get; set; }
    public DateTime OccurredAt { get; set; }
    public string Note { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<long> TagIds { get; set; } = new();
}

public class Budget
{
    public long Id { get; set; }
    public long LedgerId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    /// <summary>预算金额（分）</summary>
    public long Amount { get; set; }
}

/// <summary>周期记账规则</summary>
public class RecurringBill
{
    public long Id { get; set; }
    public long LedgerId { get; set; }
    /// <summary>生成账单的类型：支出/收入/转账</summary>
    public TxType Type { get; set; } = TxType.Expense;
    /// <summary>展示分类：0=周期记账 1=周期转账 2=基金定投</summary>
    public int Kind { get; set; }

    // ---- 重复规则 ----
    public RepeatMode RepeatMode { get; set; } = RepeatMode.Daily;
    /// <summary>自定义：每 N 个单位</summary>
    public int Interval { get; set; } = 1;
    public RepeatUnit IntervalUnit { get; set; } = RepeatUnit.Day;
    public RecurringEndMode EndMode { get; set; } = RecurringEndMode.Never;
    public DateTime? EndDate { get; set; }
    public int? EndCount { get; set; }
    /// <summary>生效日期</summary>
    public DateTime StartDate { get; set; } = DateTime.Today;
    public BillTimeMode BillTimeMode { get; set; } = BillTimeMode.OnAdd;
    public int FixedHour { get; set; } = 9;
    public int FixedMinute { get; set; } = 0;

    // ---- 账单内容 ----
    public long CategoryId { get; set; }
    public long AccountId { get; set; }
    public long ToAccountId { get; set; }
    /// <summary>金额（分）</summary>
    public long Amount { get; set; }
    public string Note { get; set; } = "";
    /// <summary>标签 Id，逗号分隔</summary>
    public string TagIds { get; set; } = "";
    public bool IsReimbursable { get; set; }       // 报销
    public bool ExcludeFromIncome { get; set; }    // 不计入收支
    public bool ExcludeFromBudget { get; set; }    // 不计入预算

    public bool Enabled { get; set; } = true;

    // ---- 生成跟踪 ----
    /// <summary>上次生成到的日期（已生成到这一天，不含这一天之后）</summary>
    public DateTime? LastRunDate { get; set; }
    public int GeneratedCount { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
