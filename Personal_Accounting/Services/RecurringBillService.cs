using Personal_Accounting.Models;

namespace Personal_Accounting.Services;

/// <summary>周期记账：到期账单生成 + 显示文本</summary>
public class RecurringBillService
{
    private readonly RecurringBillRepository _repo;
    private readonly TransactionRepository _tx;

    public RecurringBillService(RecurringBillRepository repo, TransactionRepository tx)
    {
        _repo = repo;
        _tx = tx;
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
            catch
            {
                // 单条规则失败不影响其他规则与应用启动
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

        var cursor = bill.LastRunDate.HasValue
            ? StepOnce(bill, bill.LastRunDate.Value)
            : bill.StartDate.Date;

        var count = 0;
        var safety = 0;
        while (cursor.Date <= today.Date && safety < 10000)
        {
            safety++;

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
            await CreateTransactionAsync(bill, occurred);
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

        await _repo.UpdateRunStateAsync(bill);
        if (!bill.Enabled) await _repo.SetEnabledAsync(bill.Id, false);
        return count;
    }

    private async Task CreateTransactionAsync(RecurringBill bill, DateTime occurredAt)
    {
        var tx = new Transaction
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
        };
        await _tx.AddAsync(tx);
    }

    private static List<long> ParseTags(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return new List<long>();
        var list = new List<long>();
        foreach (var part in s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (long.TryParse(part, out var id)) list.Add(id);
        return list;
    }

    // ---------- 日期步进 ----------

    internal static DateTime StepOnce(RecurringBill b, DateTime d) => b.RepeatMode switch
    {
        RepeatMode.Daily or RepeatMode.Weekdays or RepeatMode.LegalWorkday or RepeatMode.LegalHoliday
            => d.AddDays(1),
        RepeatMode.Weekly => d.AddDays(7),
        RepeatMode.Monthly => AddMonthsClamped(d, 1, b.StartDate.Day),
        RepeatMode.Yearly => AddYearsClamped(d, 1, b.StartDate.Month, b.StartDate.Day),
        RepeatMode.Custom => CustomStep(d, b.Interval, b.IntervalUnit, b.StartDate),
        _ => d.AddDays(1),
    };

    private static bool DateQualifies(RecurringBill b, DateTime d) => b.RepeatMode switch
    {
        RepeatMode.Weekdays or RepeatMode.LegalWorkday
            => d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday,
        RepeatMode.LegalHoliday
            => d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday,
        _ => true,
    };

    private static DateTime BuildOccurredAt(RecurringBill b, DateTime date)
    {
        var time = b.BillTimeMode == BillTimeMode.Fixed
            ? new TimeSpan(b.FixedHour, b.FixedMinute, 0)
            : DateTime.Now.TimeOfDay;
        return date.Date.Add(time);
    }

    private static DateTime AddMonthsClamped(DateTime d, int months, int targetDay)
    {
        var baseDate = new DateTime(d.Year, d.Month, 1).AddMonths(months);
        var day = Math.Min(targetDay, DateTime.DaysInMonth(baseDate.Year, baseDate.Month));
        return new DateTime(baseDate.Year, baseDate.Month, day);
    }

    private static DateTime AddYearsClamped(DateTime d, int years, int targetMonth, int targetDay)
    {
        var year = d.Year + years;
        var month = Math.Min(targetMonth, 12);
        var day = Math.Min(targetDay, DateTime.DaysInMonth(year, month));
        return new DateTime(year, month, day);
    }

    private static DateTime CustomStep(DateTime d, int interval, RepeatUnit unit, DateTime start)
    {
        var n = Math.Max(1, interval);
        return unit switch
        {
            RepeatUnit.Day => d.AddDays(n),
            RepeatUnit.Week => d.AddDays(7 * n),
            RepeatUnit.Month => AddMonthsClamped(d, n, start.Day),
            RepeatUnit.Year => AddYearsClamped(d, n, start.Month, start.Day),
            _ => d.AddDays(n),
        };
    }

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
        RepeatMode.LegalWorkday => "法定工作日",
        RepeatMode.LegalHoliday => "法定节假日",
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
