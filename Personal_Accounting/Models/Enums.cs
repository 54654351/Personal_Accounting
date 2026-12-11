namespace Personal_Accounting.Models;

/// <summary>账单类型</summary>
public enum TxType
{
    Expense = 0,
    Income = 1,
    Transfer = 2
}

/// <summary>账户类型</summary>
public enum AccountKind
{
    Cash = 0,
    BankCard = 1,
    Alipay = 2,
    WeChat = 3,
    Investment = 4,
    Debt = 5,
    Reimbursement = 6,
    Other = 7,
    CreditCard = 8,
    Prepaid = 9
}

public static class AccountKindInfo
{
    public static string Name(AccountKind kind) => kind switch
    {
        AccountKind.Cash => "现金",
        AccountKind.BankCard => "银行卡",
        AccountKind.Alipay => "支付宝",
        AccountKind.WeChat => "微信",
        AccountKind.Investment => "理财",
        AccountKind.Debt => "债务",
        AccountKind.Reimbursement => "报销",
        AccountKind.CreditCard => "信用卡",
        AccountKind.Prepaid => "充值卡",
        _ => "其他"
    };

    public static string Icon(AccountKind kind) => kind switch
    {
        AccountKind.Cash => "💵",
        AccountKind.BankCard => "🏦",
        AccountKind.Alipay => "🔷",
        AccountKind.WeChat => "💬",
        AccountKind.Investment => "📈",
        AccountKind.Debt => "📉",
        AccountKind.Reimbursement => "🧾",
        AccountKind.CreditCard => "💳",
        AccountKind.Prepaid => "🎫",
        _ => "🪙"
    };

    /// <summary>信贷账户：余额表示欠款，计入负资产</summary>
    public static bool IsCredit(AccountKind kind) => kind == AccountKind.CreditCard;

    /// <summary>是否属于正资产（信用卡、债务、报销另算）</summary>
    public static bool CountsAsAsset(AccountKind kind) =>
        kind is AccountKind.Cash or AccountKind.BankCard or AccountKind.Alipay
             or AccountKind.WeChat or AccountKind.Investment or AccountKind.Prepaid
             or AccountKind.Other;

    public static AccountKind[] All => new[]
    {
        AccountKind.Cash, AccountKind.BankCard, AccountKind.Alipay, AccountKind.WeChat,
        AccountKind.Prepaid, AccountKind.CreditCard,
        AccountKind.Investment, AccountKind.Debt, AccountKind.Reimbursement, AccountKind.Other
    };
}

/// <summary>周期记账的重复周期</summary>
public enum RepeatMode
{
    Custom = 0,       // 自定义：每 N 天/周/月/年
    Daily = 1,        // 每天
    Weekly = 2,       // 每周（按生效日的星期）
    Monthly = 3,      // 每月（按生效日的日期）
    Yearly = 4,       // 每年（按生效日的月日）
    Weekdays = 5,     // 工作日（周一至周五）
    LegalWorkday = 6, // 法定工作日（近似：周一至周五）
    LegalHoliday = 7, // 法定节假日（近似：周六周日）
}

/// <summary>周期记账的结束方式</summary>
public enum RecurringEndMode
{
    Never = 0,   // 永不结束
    ByDate = 1,  // 结束日期
    ByCount = 2, // 重复次数
}

/// <summary>自定义重复的时间单位</summary>
public enum RepeatUnit
{
    Day = 0,
    Week = 1,
    Month = 2,
    Year = 3,
}

/// <summary>账单时间模式</summary>
public enum BillTimeMode
{
    OnAdd = 0,   // 按添加时间
    Fixed = 1,   // 固定时间
}
