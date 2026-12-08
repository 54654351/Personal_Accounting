namespace Personal_Accounting.Utilities;

/// <summary>账单月起始日等周期边界计算。</summary>
public static class PeriodRules
{
    /// <summary>
    /// 返回包含 date 的账单月起始日。day 为每月起始日（1-28），
    /// 若 date 还没到本月的起始日，则归属上一个账单月。
    /// </summary>
    public static DateTime MonthStart(DateTime date, int day)
    {
        var d = Math.Clamp(day, 1, 28);
        var candidate = new DateTime(date.Year, date.Month, d);
        return date.Date < candidate ? candidate.AddMonths(-1) : candidate;
    }

    /// <summary>按设置返回一周的第一天。</summary>
    public static DateTime WeekStart(DateTime date, string weekStartSetting)
    {
        var first = weekStartSetting == "monday" ? DayOfWeek.Monday : DayOfWeek.Sunday;
        var offset = ((int)date.DayOfWeek - (int)first + 7) % 7;
        return date.Date.AddDays(-offset);
    }
}
