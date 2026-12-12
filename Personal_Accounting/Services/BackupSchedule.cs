namespace Personal_Accounting.Services;

/// <summary>定时备份的日历规则（纯逻辑，便于单元测试）。</summary>
public static class BackupSchedule
{
    public static readonly string[] Modes = { "off", "daily", "weekly", "monthly", "yearly" };

    public static string Display(string? mode) => mode switch
    {
        "daily" => "每天",
        "weekly" => "每周",
        "monthly" => "每月",
        "yearly" => "每年",
        _ => "关闭",
    };

    /// <summary>
    /// 是否已到最近一个计划备份日；同一计划日只执行一次，错过后在下一次启动/切后台时补一次。
    /// 周编号：周一=1、周日=7；月日范围 1~31；年月份范围 1~12。
    /// </summary>
    public static bool IsDue(
        string mode,
        DateTime last,
        DateTime now,
        int weekDay = 1,
        int monthDay = 1,
        int yearMonth = 1,
        int yearDay = 1)
    {
        if (mode is not ("daily" or "weekly" or "monthly" or "yearly")) return false;
        if (last == DateTime.MinValue) return true;
        if (now <= last) return false;

        var scheduled = GetLatestScheduledDate(mode, now, weekDay, monthDay, yearMonth, yearDay);
        return scheduled.HasValue && last.Date < scheduled.Value;
    }

    /// <summary>计算截至 <paramref name="now"/> 的最近一个计划备份日期（只比较日期）。</summary>
    public static DateTime? GetLatestScheduledDate(
        string mode,
        DateTime now,
        int weekDay = 1,
        int monthDay = 1,
        int yearMonth = 1,
        int yearDay = 1)
    {
        var today = now.Date;
        switch (mode)
        {
            case "daily":
                return today;

            case "weekly":
            {
                var target = NormalizeWeekDay(weekDay);
                var current = ((int)today.DayOfWeek + 6) % 7 + 1; // 周一=1、周日=7
                var date = today.AddDays(target - current);
                if (date > today) date = date.AddDays(-7);
                return date;
            }

            case "monthly":
            {
                var day = Math.Clamp(monthDay, 1, 31);
                var date = BuildMonthDate(today.Year, today.Month, day);
                if (date > today)
                {
                    var previous = new DateTime(today.Year, today.Month, 1).AddMonths(-1);
                    date = BuildMonthDate(previous.Year, previous.Month, day);
                }
                return date;
            }

            case "yearly":
            {
                var month = Math.Clamp(yearMonth, 1, 12);
                var day = Math.Clamp(yearDay, 1, 31);
                var date = BuildYearDate(today.Year, month, day);
                if (date > today) date = BuildYearDate(today.Year - 1, month, day);
                return date;
            }

            default:
                return null;
        }
    }

    /// <summary>主设置行显示的完整周期摘要。</summary>
    public static string Summary(
        string? mode,
        int weekDay = 1,
        int monthDay = 1,
        int yearMonth = 1,
        int yearDay = 1) => mode switch
    {
        "daily" => "每天",
        "weekly" => $"每{WeekdayText(weekDay)}",
        "monthly" => $"每月{Math.Clamp(monthDay, 1, 31)}日",
        "yearly" => $"每年{Math.Clamp(yearMonth, 1, 12)}月{Math.Clamp(yearDay, 1, 31)}日",
        _ => "关闭",
    };

    /// <summary>日期选择行使用的短摘要。</summary>
    public static string DateSummary(
        string? mode,
        int weekDay = 1,
        int monthDay = 1,
        int yearMonth = 1,
        int yearDay = 1) => mode switch
    {
        "weekly" => WeekdayText(weekDay),
        "monthly" => $"{Math.Clamp(monthDay, 1, 31)}日",
        "yearly" => $"{Math.Clamp(yearMonth, 1, 12)}月{Math.Clamp(yearDay, 1, 31)}日",
        _ => "",
    };

    public static string WeekdayText(int weekDay) => NormalizeWeekDay(weekDay) switch
    {
        1 => "周一",
        2 => "周二",
        3 => "周三",
        4 => "周四",
        5 => "周五",
        6 => "周六",
        _ => "周日",
    };

    private static int NormalizeWeekDay(int weekDay) => weekDay is >= 1 and <= 7 ? weekDay : 1;

    /// <summary>指定日超过当月天数时，自动落到当月最后一天。</summary>
    private static DateTime BuildMonthDate(int year, int month, int requestedDay) =>
        new(year, month, Math.Min(requestedDay, DateTime.DaysInMonth(year, month)));

    private static DateTime BuildYearDate(int year, int month, int requestedDay)
    {
        var actualMonth = Math.Clamp(month, 1, 12);
        return new DateTime(year, actualMonth,
            Math.Min(requestedDay, DateTime.DaysInMonth(year, actualMonth)));
    }
}
