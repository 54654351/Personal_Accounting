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
    /// <summary>简称（可选），列表与详情里优先展示</summary>
    public string ShortName { get; set; } = "";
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
    /// <summary>深色主题下的替代图标（为空时使用 Icon）</summary>
    public string DarkIcon { get; set; } = "";
    /// <summary>卡号后四位（可选）</summary>
    public string CardNo { get; set; } = "";
    /// <summary>所属分组，0 表示未分组</summary>
    public long GroupId { get; set; }
    /// <summary>信用卡总额度（分）</summary>
    public long CreditLimit { get; set; }
    public string Note { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IncludeInNetAssets { get; set; } = true;
    public bool IsHidden { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>账户分组：按账本隔离，用于资产页分组展示</summary>
public class AccountGroup
{
    public long Id { get; set; }
    public long LedgerId { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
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
    /// <summary>兜底分类（删除/恢复预设分类时账单迁移的目标），每个类型最多一个</summary>
    public bool IsFallback { get; set; }

    public bool IsParent => ParentId == 0;
}

public class Tag
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>标签归属的收支类型：支出 / 收入</summary>
    public TxType Type { get; set; }
}

/// <summary>自定义智能分类：一句话记账时，命中关键词就归到指定分类</summary>
public class SmartKeyword
{
    public long Id { get; set; }
    /// <summary>多个关键词以空格分隔</summary>
    public string Keywords { get; set; } = "";
    public long CategoryId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>拆成数组，供匹配用</summary>
    public string[] SplitKeywords() =>
        Keywords.Split(new[] { ' ', '\u3000', ',', '，', '、', ';', '；' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>把规则摊平成「关键词 → 分类」，按关键词长度倒序：长关键词先匹配，避免短词抢走</summary>
    public static IEnumerable<(string Keyword, long CategoryId)> Flatten(IEnumerable<SmartKeyword> rules) =>
        rules.SelectMany(r => r.SplitKeywords().Select(k => (Keyword: k, r.CategoryId)))
             .Where(x => x.Keyword.Length > 0)
             .OrderByDescending(x => x.Keyword.Length);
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
    /// <summary>不计入收支：账单仍在列表显示，但不进入收入/支出/结余与各类统计，仍计入预算。</summary>
    public bool ExcludeFromIncome { get; set; }
    /// <summary>不计入预算：账单仍在列表与收支统计显示，但不占用当月预算。</summary>
    public bool ExcludeFromBudget { get; set; }
    /// <summary>原币种代码（空表示人民币）；Amount 始终是折算后的人民币分。</summary>
    public string Currency { get; set; } = "";
    /// <summary>原币金额（分），仅当 Currency 非空时有效。</summary>
    public long OriginalAmount { get; set; }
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
