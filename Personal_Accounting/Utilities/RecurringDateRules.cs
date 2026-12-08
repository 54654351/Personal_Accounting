using Personal_Accounting.Models;

namespace Personal_Accounting.Utilities;

/// <summary>
/// 周期规则的纯日期计算，不依赖数据库或 UI，便于单元测试。
/// </summary>
public static class RecurringDateRules
{
    public static DateTime StepOnce(RecurringBill b, DateTime d) => b.RepeatMode switch
    {
        RepeatMode.Daily or RepeatMode.Weekdays or RepeatMode.LegalWorkday or RepeatMode.LegalHoliday
            => d.AddDays(1),
        RepeatMode.Weekly => d.AddDays(7),
        RepeatMode.Monthly => AddMonthsClamped(d, 1, b.StartDate.Day),
        RepeatMode.Yearly => AddYearsClamped(d, 1, b.StartDate.Month, b.StartDate.Day),
        RepeatMode.Custom => CustomStep(d, b.Interval, b.IntervalUnit, b.StartDate),
        _ => d.AddDays(1),
    };

    public static bool DateQualifies(RecurringBill b, DateTime d) => b.RepeatMode switch
    {
        RepeatMode.Weekdays or RepeatMode.LegalWorkday
            => d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday,
        RepeatMode.LegalHoliday
            => d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday,
        _ => true,
    };

    public static DateTime BuildOccurredAt(RecurringBill b, DateTime date)
    {
        var time = b.BillTimeMode == BillTimeMode.Fixed
            ? new TimeSpan(b.FixedHour, b.FixedMinute, 0)
            : DateTime.Now.TimeOfDay;
        return date.Date.Add(time);
    }

    public static DateTime AddMonthsClamped(DateTime d, int months, int targetDay)
    {
        var baseDate = new DateTime(d.Year, d.Month, 1).AddMonths(months);
        var day = Math.Min(targetDay, DateTime.DaysInMonth(baseDate.Year, baseDate.Month));
        return new DateTime(baseDate.Year, baseDate.Month, day);
    }

    public static DateTime AddYearsClamped(DateTime d, int years, int targetMonth, int targetDay)
    {
        var year = d.Year + years;
        var month = Math.Min(targetMonth, 12);
        var day = Math.Min(targetDay, DateTime.DaysInMonth(year, month));
        return new DateTime(year, month, day);
    }

    public static DateTime CustomStep(DateTime d, int interval, RepeatUnit unit, DateTime start)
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
}
