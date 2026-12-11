using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.Services;

/// <summary>周期记账：到期账单生成 + 显示文本</summary>
public class RecurringBillService
{
    private readonly RecurringBillRepository _repo;
    private readonly TransactionRepository _tx;
    private readonly LedgerRepository _ledgers;
    private readonly AccountRepository _accounts;
    private readonly CategoryRepository _categories;

    public RecurringBillService(RecurringBillRepository repo, TransactionRepository tx,
        LedgerRepository ledgers, AccountRepository accounts, CategoryRepository categories)
    {
        _repo = repo;
        _tx = tx;
        _ledgers = ledgers;
        _accounts = accounts;
        _categories = categories;
    }

    /// <summary>生成所有已到期待生成的周期账单（幂等，可在启动时反复调用）</summary>
    public async Task<int> GenerateDueAsync(DateTime? today = null)
    {
        var now = today ?? DateTime.Now;
        var rules = await _repo.GetActiveAsync();
        var total = 0;
        foreach (var rule in rules)
        {
            try
            {
                total += await GenerateForRuleAsync(rule, now);
            }
            catch (Exception ex)
            {
                // 单条规则失败不影响其他规则与应用启动，但必须留痕。
                AppDiagnostics.Log($"周期规则 {rule.Id} 生成失败，已跳过。", ex);
            }
        }
        return total;
    }

    /// <summary>为单条规则生成截止到 today 的所有到期账单</summary>
    public async Task<int> GenerateForRuleAsync(RecurringBill bill, DateTime today)
    {
        if (!bill.Enabled || bill.Amount <= 0) return 0;
        if (bill.Type != TxType.Transfer && bill.CategoryId == 0) return 0;
        if (bill.AccountId == 0) return 0;

        // 账本/账户/分类可能已被删除（旧版本不会级联清理），此时停用规则，避免持续产生脏数据。
        if (!await IsRuleValidAsync(bill))
        {
            AppDiagnostics.Log($"周期规则 {bill.Id} 引用了已删除的账本/账户/分类，已自动停用。");
            await _repo.SetEnabledAsync(bill.Id, false);
            bill.Enabled = false;
            return 0;
        }

        var cursor = bill.LastRunDate.HasValue
            ? StepOnce(bill, bill.LastRunDate.Value)
            : bill.StartDate.Date;

        // 只补最近 90 天，避免历史很长的规则在启动时生成成千上万条账单。
        var earliest = today.Date.AddDays(-90);
        var count = 0;
        var safety = 0;
        var pending = new List<Transaction>();
        while (cursor.Date <= today.Date && safety < 10000 && count < 200)
        {
            safety++;

            if (cursor.Date < earliest)
            {
                cursor = StepOnce(bill, cursor);
                continue;
            }

            // 结束条件：结束日期
            if (bill.EndMode == RecurringEndMode.ByDate && bill.EndDate.HasValue
                && cursor.Date > bill.EndDate.Value.Date)
            {
                bill.Enabled = false;
                break;
            }
            // 结束条件：次数
            if (bill.EndMode == RecurringEndMode.ByCount && bill.EndCount.HasValue
                && bill.GeneratedCount >= bill.EndCount.Value)
            {
                bill.Enabled = false;
                break;
            }

            // 工作日/节假日过滤
            if (!DateQualifies(bill, cursor))
            {
                cursor = StepOnce(bill, cursor);
                continue;
            }

            var occurred = BuildOccurredAt(bill, cursor);
            pending.Add(BuildTransaction(bill, occurred));
            count++;
            bill.GeneratedCount++;
            bill.LastRunDate = cursor.Date;

            if (bill.EndMode == RecurringEndMode.ByCount && bill.EndCount.HasValue
                && bill.GeneratedCount >= bill.EndCount.Value)
            {
                bill.Enabled = false;
                break;
            }

            cursor = StepOnce(bill, cursor);
        }

        if (count >= 200 || safety >= 10000)
            AppDiagnostics.Log($"周期规则 {bill.Id} 本次仅补生成 {count} 条，剩余部分将在下次启动继续生成（限最近 90 天/每次 200 条）。");

        // 一次性写入，成功后再推进生成位置；中途失败不会留下部分账单和错误的 LastRunDate。
        await _tx.AddRangeAsync(pending);
        await _repo.UpdateRunStateAsync(bill);
        if (!bill.Enabled) await _repo.SetEnabledAsync(bill.Id, false);
        return count;
    }

    private async Task<bool> IsRuleValidAsync(RecurringBill bill)
    {
        if (!await _ledgers.ExistsAsync(bill.LedgerId)) return false;
        if (await _accounts.GetAsync(bill.AccountId) == null) return false;
        if (bill.Type == TxType.Transfer && bill.ToAccountId > 0
            && await _accounts.GetAsync(bill.ToAccountId) == null) return false;
        if (bill.Type != TxType.Transfer && await _categories.GetByIdAsync(bill.CategoryId) == null) return false;
        return true;
    }

    private static Transaction BuildTransaction(RecurringBill bill, DateTime occurredAt) => new()
    {
        LedgerId = bill.LedgerId,
        Type = bill.Type,
        Amount = bill.Amount,
        CategoryId = bill.CategoryId,
        AccountId = bill.AccountId,
        ToAccountId = bill.ToAccountId,
        OccurredAt = occurredAt,
        Note = bill.Note ?? "",
        TagIds = ParseTags(bill.TagIds),
        // 周期规则上的两个开关必须落到生成的账单上，否则只是「看起来能开」的死设置
        ExcludeFromIncome = bill.ExcludeFromIncome,
        ExcludeFromBudget = bill.ExcludeFromBudget,
    };

    private static List<long> ParseTags(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return new List<long>();
        var list = new List<long>();
        foreach (var part in s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (long.TryParse(part, out var id)) list.Add(id);
        return list;
    }

    // ---------- 日期步进（纯逻辑抽到 Utilities/RecurringDateRules，便于单测） ----------

    internal static DateTime StepOnce(RecurringBill b, DateTime d) => RecurringDateRules.StepOnce(b, d);
    private static bool DateQualifies(RecurringBill b, DateTime d) => RecurringDateRules.DateQualifies(b, d);
    private static DateTime BuildOccurredAt(RecurringBill b, DateTime date) => RecurringDateRules.BuildOccurredAt(b, date);

    // ---------- 显示文本 ----------

    public static string KindText(int kind) => kind switch
    {
        1 => "周期转账",
        2 => "基金定投",
        _ => "周期记账",
    };

    public static string RepeatSummary(RecurringBill b) => b.RepeatMode switch
    {
        RepeatMode.Custom => $"每{b.Interval}{UnitText(b.IntervalUnit)}",
        RepeatMode.Daily => "每天",
        RepeatMode.Weekly => $"每周（{WeekdayText(b.StartDate.DayOfWeek)}）",
        RepeatMode.Monthly => $"每月（{b.StartDate.Day}日）",
        RepeatMode.Yearly => $"每年（{b.StartDate.Month}月{b.StartDate.Day:D2}日）",
        RepeatMode.Weekdays => "工作日（周一至周五）",
        RepeatMode.LegalWorkday => "法定工作日（按周一至周五）",
        RepeatMode.LegalHoliday => "法定节假日（按周六周日）",
        _ => "每天",
    };

    public static string EndSummary(RecurringBill b) => b.EndMode switch
    {
        RecurringEndMode.ByDate when b.EndDate.HasValue => $"到 {b.EndDate.Value:yyyy-MM-dd}",
        RecurringEndMode.ByCount when b.EndCount.HasValue => $"共 {b.EndCount.Value} 次",
        _ => "永不结束",
    };

    public static string UnitText(RepeatUnit u) => u switch
    {
        RepeatUnit.Day => "天",
        RepeatUnit.Week => "周",
        RepeatUnit.Month => "月",
        _ => "年",
    };

    public static string WeekdayText(DayOfWeek w) => w switch
    {
        DayOfWeek.Monday => "周一",
        DayOfWeek.Tuesday => "周二",
        DayOfWeek.Wednesday => "周三",
        DayOfWeek.Thursday => "周四",
        DayOfWeek.Friday => "周五",
        DayOfWeek.Saturday => "周六",
        _ => "周日",
    };

    /// <summary>下一次将生成的日期（含今天若尚未生成）</summary>
    public static DateTime? NextRunDate(RecurringBill b, bool respectEnabled = true)
    {
        if (respectEnabled && !b.Enabled) return null;
        if (b.EndMode == RecurringEndMode.ByDate && b.EndDate.HasValue
            && b.StartDate.Date > b.EndDate.Value.Date) return null;

        var cursor = b.LastRunDate.HasValue ? StepOnce(b, b.LastRunDate.Value) : b.StartDate.Date;
        var safety = 0;
        while (safety < 10000)
        {
            safety++;
            if (b.EndMode == RecurringEndMode.ByDate && b.EndDate.HasValue
                && cursor.Date > b.EndDate.Value.Date) return null;
            if (b.EndMode == RecurringEndMode.ByCount && b.EndCount.HasValue
                && b.GeneratedCount >= b.EndCount.Value) return null;
            if (DateQualifies(b, cursor)) return cursor.Date;
            cursor = StepOnce(b, cursor);
        }
        return null;
    }

    public static string NextRunText(RecurringBill b, bool respectEnabled = true)
    {
        if (respectEnabled && !b.Enabled) return "已停用";
        var next = NextRunDate(b, false);
        if (next == null) return "已结束";
        if (next.Value.Date == DateTime.Today) return "今天";
        if (next.Value.Date == DateTime.Today.AddDays(1)) return "明天";
        return next.Value.ToString("MM月dd日");
    }
}
