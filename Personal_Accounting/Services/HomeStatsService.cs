using Microsoft.Maui.Storage;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.Services;

/// <summary>
/// 首页汇总卡四项数据的取值与计算。
/// 四项槽位保存在 Preferences（home_stat_slot1~4），
/// 首页与「数据设置」页共用这里的取值与格式化逻辑，保证两处数字一致。
/// </summary>
public sealed class HomeStatsService
{
    /// <summary>汇总卡固定四个槽位：上排三个 + 下方一个大号</summary>
    public const int SlotCount = 4;

    /// <summary>可选数据项（顺序与「数据设置」的选择列表一致）</summary>
    public static readonly string[] AllKeys =
    {
        "本月支出", "本月收入", "本月结余", "剩余预算", "预算支出", "剩余日预算", "预算日消费",
        "日均消费", "日均收入", "总资产", "负债资产", "净资产", "本年支出", "本年收入", "本年结余",
        "今日收入", "今日支出", "今日结余", "本周收入", "本周支出", "本周结余",
        "总收入", "总支出", "总结余", "待报销", "已报销",
    };

    /// <summary>默认四项：本月收入 / 本月结余 / 剩余预算 / 本月支出</summary>
    private static readonly string[] DefaultSlots = { "本月收入", "本月结余", "剩余预算", "本月支出" };

    private readonly TransactionRepository _transactions;
    private readonly BudgetRepository _budgets;
    private readonly AccountRepository _accounts;
    private readonly AppSettings _settings;

    public HomeStatsService(TransactionRepository transactions, BudgetRepository budgets,
        AccountRepository accounts, AppSettings settings)
    {
        _transactions = transactions;
        _budgets = budgets;
        _accounts = accounts;
        _settings = settings;
    }

    /// <summary>读取四个槽位的数据项；历史值不合法时回落到默认项</summary>
    public string[] GetSelectedKeys()
    {
        var keys = new string[SlotCount];
        for (var i = 0; i < SlotCount; i++)
        {
            var saved = Preferences.Default.Get(SlotKey(i), DefaultSlots[i]);
            keys[i] = Array.IndexOf(AllKeys, saved) >= 0 ? saved : DefaultSlots[i];
        }
        return keys;
    }

    public void SaveSelectedKeys(IReadOnlyList<string> keys)
    {
        for (var i = 0; i < SlotCount; i++)
        {
            var key = i < keys.Count && Array.IndexOf(AllKeys, keys[i]) >= 0 ? keys[i] : DefaultSlots[i];
            Preferences.Default.Set(SlotKey(i), key);
        }
    }

    private static string SlotKey(int index) => $"home_stat_slot{index + 1}";

    /// <summary>
    /// 一次取回当月汇总（收入 / 支出 / 预算占用 / 预算金额），
    /// 首页与数据设置页都从这份快照出发，避免同一份数据算两遍。
    /// </summary>
    public async Task<HomeStatsSnapshot> LoadMonthAsync(long ledgerId)
    {
        var today = DateTime.Today;
        var start = PeriodRules.MonthStart(today, _settings.BillMonthStart);
        var end = start.AddMonths(1);

        // 与首页原有口径一致：「不计入收支」只从收支剔除，「不计入预算」只从预算占用剔除
        var list = await _transactions.GetRangeAsync(ledgerId, start, end);
        long income = 0, expense = 0, budgetExpense = 0;
        foreach (var t in list)
        {
            if (t.Type == TxType.Income)
            {
                if (!t.ExcludeFromIncome) income += t.Amount;
            }
            else if (t.Type == TxType.Expense)
            {
                if (!t.ExcludeFromIncome) expense += t.Amount;
                if (!t.ExcludeFromBudget) budgetExpense += t.Amount;
            }
        }

        var budget = await _budgets.GetAsync(ledgerId, today.Year, today.Month);
        return new HomeStatsSnapshot
        {
            Start = start,
            End = end,
            Income = income,
            Expense = expense,
            BudgetExpense = budgetExpense,
            Budget = budget,
        };
    }

    /// <summary>
    /// 按槽位数据项解析金额文本。只查询实际用到的周期，
    /// 默认四项（本月收入 / 结余 / 剩余预算 / 本月支出）走的仍是原来那一次月度查询。
    /// </summary>
    public async Task<IReadOnlyList<string>> ResolveTextsAsync(long ledgerId, HomeStatsSnapshot month,
        IReadOnlyList<string> keys, IReadOnlyList<Account>? accounts = null)
    {
        var texts = new string[keys.Count];
        var today = DateTime.Today;

        (long Income, long Expense)? todayTotals = null;
        (long Income, long Expense)? weekTotals = null;
        (long Income, long Expense)? yearTotals = null;
        (long Income, long Expense)? allTotals = null;
        (long Total, long Debt, long Pending, long Settled)? assets = null;

        var monthDays = Math.Max(1, (month.End.Date - month.Start.Date).Days);
        var elapsedDays = Math.Clamp((today - month.Start.Date).Days + 1, 1, monthDays);
        var daysLeft = Math.Max(1, (month.End.Date - today).Days);

        // 本地函数按需取数：没选中的周期不会产生查询
        async Task<(long Income, long Expense)> GetTodayAsync()
        {
            todayTotals ??= await _transactions.GetTotalsAsync(ledgerId, today, today.AddDays(1));
            return todayTotals.Value;
        }

        async Task<(long Income, long Expense)> GetWeekAsync()
        {
            if (weekTotals == null)
            {
                var start = PeriodRules.WeekStart(today, _settings.WeekStart);
                weekTotals = await _transactions.GetTotalsAsync(ledgerId, start, start.AddDays(7));
            }
            return weekTotals.Value;
        }

        async Task<(long Income, long Expense)> GetYearAsync()
        {
            if (yearTotals == null)
            {
                var start = new DateTime(today.Year, 1, 1);
                yearTotals = await _transactions.GetTotalsAsync(ledgerId, start, start.AddYears(1));
            }
            return yearTotals.Value;
        }

        async Task<(long Income, long Expense)> GetAllTimeAsync()
        {
            // 覆盖全部历史（数据库日期以 yyyy-MM-dd 字符串存储，区间比较安全）
            allTotals ??= await _transactions.GetTotalsAsync(ledgerId, new DateTime(1900, 1, 1), new DateTime(2100, 1, 1));
            return allTotals.Value;
        }

        async Task<(long Total, long Debt, long Pending, long Settled)> GetAssetsAsync()
        {
            if (assets == null)
            {
                var list = accounts ?? await _accounts.GetAllAsync(ledgerId);
                assets = ComputeAssets(list);
            }
            return assets.Value;
        }

        for (var i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            switch (key)
            {
                case "本月收入":
                    texts[i] = Money.Format(month.Income);
                    break;
                case "本月支出":
                    texts[i] = Money.Format(month.Expense);
                    break;
                case "本月结余":
                    texts[i] = Money.Format(month.Income - month.Expense);
                    break;
                case "剩余预算":
                    texts[i] = month.Budget > 0 ? Money.Format(month.Budget - month.BudgetExpense) : "未设置";
                    break;
                case "预算支出":
                    texts[i] = Money.Format(month.BudgetExpense);
                    break;
                case "剩余日预算":
                    texts[i] = month.Budget > 0 ? Money.Format((month.Budget - month.BudgetExpense) / daysLeft) : "未设置";
                    break;
                case "预算日消费":
                    texts[i] = month.Budget > 0 ? Money.Format(month.Budget / monthDays) : "未设置";
                    break;
                case "日均消费":
                    texts[i] = Money.Format(month.Expense / elapsedDays);
                    break;
                case "日均收入":
                    texts[i] = Money.Format(month.Income / elapsedDays);
                    break;
                case "本年收入":
                    texts[i] = Money.Format((await GetYearAsync()).Income);
                    break;
                case "本年支出":
                    texts[i] = Money.Format((await GetYearAsync()).Expense);
                    break;
                case "本年结余":
                    {
                        var (income, expense) = await GetYearAsync();
                        texts[i] = Money.Format(income - expense);
                        break;
                    }
                case "今日收入":
                    texts[i] = Money.Format((await GetTodayAsync()).Income);
                    break;
                case "今日支出":
                    texts[i] = Money.Format((await GetTodayAsync()).Expense);
                    break;
                case "今日结余":
                    {
                        var (income, expense) = await GetTodayAsync();
                        texts[i] = Money.Format(income - expense);
                        break;
                    }
                case "本周收入":
                    texts[i] = Money.Format((await GetWeekAsync()).Income);
                    break;
                case "本周支出":
                    texts[i] = Money.Format((await GetWeekAsync()).Expense);
                    break;
                case "本周结余":
                    {
                        var (income, expense) = await GetWeekAsync();
                        texts[i] = Money.Format(income - expense);
                        break;
                    }
                case "总收入":
                    texts[i] = Money.Format((await GetAllTimeAsync()).Income);
                    break;
                case "总支出":
                    texts[i] = Money.Format((await GetAllTimeAsync()).Expense);
                    break;
                case "总结余":
                    {
                        var (income, expense) = await GetAllTimeAsync();
                        texts[i] = Money.Format(income - expense);
                        break;
                    }
                case "总资产":
                    texts[i] = Money.Format((await GetAssetsAsync()).Total);
                    break;
                case "负债资产":
                    texts[i] = Money.Format((await GetAssetsAsync()).Debt);
                    break;
                case "净资产":
                    {
                        var value = await GetAssetsAsync();
                        texts[i] = Money.Format(value.Total - value.Debt);
                        break;
                    }
                case "待报销":
                    texts[i] = Money.Format((await GetAssetsAsync()).Pending);
                    break;
                case "已报销":
                    texts[i] = Money.Format((await GetAssetsAsync()).Settled);
                    break;
                default:
                    texts[i] = "0.00";
                    break;
            }
        }

        return texts;
    }

    /// <summary>汇总卡下方大号金额的字号：数字太长时收小，避免被右侧装饰挤压</summary>
    public static double BigValueFontSize(string text) => text.Length switch
    {
        >= 16 => 22,
        >= 13 => 26,
        >= 11 => 30,
        _ => 34,
    };

    /// <summary>与资产页相同的口径：隐藏账户与「不计入净资产」的账户都不参与</summary>
    private static (long Total, long Debt, long Pending, long Settled) ComputeAssets(IReadOnlyList<Account> all)
    {
        var counted = all.Where(a => !a.IsHidden && a.IncludeInNetAssets).ToList();

        var cashLike = counted
            .Where(a => a.Kind is AccountKind.Cash or AccountKind.BankCard or AccountKind.Alipay
                        or AccountKind.WeChat or AccountKind.Prepaid or AccountKind.Other)
            .Sum(a => a.Balance);
        var invest = counted.Where(a => a.Kind == AccountKind.Investment).Sum(a => a.Balance);
        var recvDebt = counted.Where(a => a.Kind == AccountKind.Debt && a.SubType == "应收").Sum(a => a.Balance);
        var reimburse = counted.Where(a => a.Kind == AccountKind.Reimbursement).ToList();

        var cardDebt = counted.Where(a => AccountKindInfo.IsCredit(a.Kind)).Sum(a => a.Balance);
        var payableDebt = counted.Where(a => a.Kind == AccountKind.Debt && a.SubType == "应付").Sum(a => a.Balance);

        var total = cashLike + invest + recvDebt + reimburse.Sum(a => a.Balance);
        var debt = cardDebt + payableDebt;
        return (total, debt, reimburse.Sum(a => a.Balance), reimburse.Sum(a => a.SettledAmount));
    }
}

/// <summary>当月汇总快照（收入 / 支出 / 预算占用 / 预算金额）</summary>
public sealed class HomeStatsSnapshot
{
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
    public long Income { get; init; }
    public long Expense { get; init; }
    public long BudgetExpense { get; init; }
    public long Budget { get; init; }
}
