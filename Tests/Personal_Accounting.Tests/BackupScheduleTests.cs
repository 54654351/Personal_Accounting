using Personal_Accounting.Services;
using Xunit;

namespace Personal_Accounting.Tests;

public class BackupScheduleTests
{
    private static readonly DateTime Last = new(2026, 12, 11, 10, 0, 0); // 周五

    [Theory]
    [InlineData("off", false)]
    [InlineData("", false)]
    [InlineData("unknown", false)]
    public void Disabled_or_unknown_modes_never_due(string mode, bool expected)
    {
        Assert.Equal(expected, BackupSchedule.IsDue(mode, DateTime.MinValue, Last));
    }

    [Fact]
    public void First_run_with_no_previous_backup_is_due()
    {
        Assert.True(BackupSchedule.IsDue("daily", DateTime.MinValue, Last));
        Assert.True(BackupSchedule.IsDue("monthly", DateTime.MinValue, Last));
    }

    [Theory]
    [InlineData("daily", "2026-12-11 18:00:00", false)] // 同一天
    [InlineData("daily", "2026-12-12 00:01:00", true)]  // 次日
    [InlineData("weekly", "2026-12-13 23:00:00", false)] // 同一周（周一为起点）
    [InlineData("weekly", "2026-12-14 00:01:00", true)]  // 下周一
    [InlineData("monthly", "2026-12-31 23:59:00", false)]
    [InlineData("monthly", "2027-01-01 00:01:00", true)]
    [InlineData("yearly", "2026-12-31 23:59:00", false)]
    [InlineData("yearly", "2027-01-01 00:01:00", true)]
    public void Calendar_periods_roll_correctly(string mode, string nowText, bool expected)
    {
        var now = DateTime.Parse(nowText);
        Assert.Equal(expected, BackupSchedule.IsDue(mode, Last, now));
    }

    [Fact]
    public void Clock_skew_backwards_is_not_due()
    {
        Assert.False(BackupSchedule.IsDue("daily", Last, Last.AddHours(-1)));
    }

    [Fact]
    public void Display_names_are_chinese()
    {
        Assert.Equal("每天", BackupSchedule.Display("daily"));
        Assert.Equal("每周", BackupSchedule.Display("weekly"));
        Assert.Equal("每月", BackupSchedule.Display("monthly"));
        Assert.Equal("每年", BackupSchedule.Display("yearly"));
        Assert.Equal("关闭", BackupSchedule.Display("off"));
    }

    [Theory]
    [InlineData("2026-12-15 23:00:00", false)] // 周二，本周三还没到
    [InlineData("2026-12-16 00:01:00", true)]  // 周三
    [InlineData("2026-12-16 23:00:00", true)]   // 当天晚些时候仍可补备
    [InlineData("2026-12-17 00:01:00", true)]  // 错过周三后，周四仍会补一次
    public void Weekly_supports_specific_weekday(string nowText, bool expected)
    {
        var last = new DateTime(2026, 12, 11, 10, 0, 0); // 上周五，早于本周三
        var now = DateTime.Parse(nowText);
        Assert.Equal(expected, BackupSchedule.IsDue("weekly", last, now, weekDay: 3));
    }

    [Fact]
    public void Weekly_same_scheduled_day_does_not_run_twice()
    {
        var last = new DateTime(2026, 12, 16, 10, 0, 0); // 周三已备份
        Assert.False(BackupSchedule.IsDue("weekly", last, new DateTime(2026, 12, 16, 20, 0, 0), weekDay: 3));
        Assert.False(BackupSchedule.IsDue("weekly", last, new DateTime(2026, 12, 22, 23, 0, 0), weekDay: 3));
        Assert.True(BackupSchedule.IsDue("weekly", last, new DateTime(2026, 12, 23, 8, 0, 0), weekDay: 3));
    }

    [Fact]
    public void Weekly_sunday_uses_seven_not_zero()
    {
        var sunday = new DateTime(2026, 12, 13, 9, 0, 0);
        Assert.Equal(sunday.Date, BackupSchedule.GetLatestScheduledDate("weekly", sunday, weekDay: 7));
        Assert.True(BackupSchedule.IsDue("weekly", sunday.AddDays(-7), sunday, weekDay: 7));
    }

    [Theory]
    [InlineData("2026-12-14 23:59:00", false)]
    [InlineData("2026-12-15 00:01:00", true)]
    [InlineData("2027-01-14 23:59:00", false)]
    [InlineData("2027-01-15 00:01:00", true)]
    public void Monthly_supports_specific_day(string nowText, bool expected)
    {
        var now = DateTime.Parse(nowText);
        var last = new DateTime(now.Year, now.Month, 10, 10, 0, 0);
        Assert.Equal(expected, BackupSchedule.IsDue("monthly", last, now, monthDay: 15));
    }

    [Fact]
    public void Monthly_missing_day_falls_back_to_month_end()
    {
        Assert.Equal(new DateTime(2027, 2, 28),
            BackupSchedule.GetLatestScheduledDate("monthly", new DateTime(2027, 2, 28, 12, 0, 0), monthDay: 31));
        Assert.Equal(new DateTime(2027, 4, 30),
            BackupSchedule.GetLatestScheduledDate("monthly", new DateTime(2027, 4, 30, 12, 0, 0), monthDay: 31));

        var last = new DateTime(2027, 1, 31, 10, 0, 0);
        Assert.True(BackupSchedule.IsDue("monthly", last, new DateTime(2027, 2, 28, 9, 0, 0), monthDay: 31));
        Assert.False(BackupSchedule.IsDue("monthly", new DateTime(2027, 2, 28, 10, 0, 0),
            new DateTime(2027, 3, 30, 23, 0, 0), monthDay: 31));
        Assert.True(BackupSchedule.IsDue("monthly", new DateTime(2027, 2, 28, 10, 0, 0),
            new DateTime(2027, 3, 31, 8, 0, 0), monthDay: 31));
    }

    [Theory]
    [InlineData(6, 1, "2026-05-31 23:59:00", false)]
    [InlineData(6, 1, "2026-06-01 00:01:00", true)]
    [InlineData(6, 1, "2027-05-31 23:59:00", false)]
    [InlineData(6, 1, "2027-06-01 00:01:00", true)]
    public void Yearly_supports_specific_month_and_day(int month, int day, string nowText, bool expected)
    {
        var now = DateTime.Parse(nowText);
        var last = new DateTime(now.Year - 1, 6, 1, 10, 0, 0);
        Assert.Equal(expected, BackupSchedule.IsDue("yearly", last, now,
            yearMonth: month, yearDay: day));
    }

    [Fact]
    public void Yearly_february_29_uses_last_day_in_non_leap_years()
    {
        Assert.Equal(new DateTime(2025, 2, 28),
            BackupSchedule.GetLatestScheduledDate("yearly", new DateTime(2025, 12, 31), yearMonth: 2, yearDay: 29));
        Assert.Equal(new DateTime(2028, 2, 29),
            BackupSchedule.GetLatestScheduledDate("yearly", new DateTime(2028, 12, 31), yearMonth: 2, yearDay: 29));

        var last = new DateTime(2024, 2, 29, 10, 0, 0);
        Assert.True(BackupSchedule.IsDue("yearly", last, new DateTime(2025, 2, 28, 9, 0, 0),
            yearMonth: 2, yearDay: 29));
        Assert.False(BackupSchedule.IsDue("yearly", new DateTime(2025, 2, 28, 10, 0, 0),
            new DateTime(2026, 2, 27, 23, 0, 0), yearMonth: 2, yearDay: 29));
    }

    [Fact]
    public void Summaries_include_selected_date()
    {
        Assert.Equal("每周三", BackupSchedule.Summary("weekly", weekDay: 3));
        Assert.Equal("每月15日", BackupSchedule.Summary("monthly", monthDay: 15));
        Assert.Equal("每年6月1日", BackupSchedule.Summary("yearly", yearMonth: 6, yearDay: 1));
        Assert.Equal("周三", BackupSchedule.DateSummary("weekly", weekDay: 3));
        Assert.Equal("15日", BackupSchedule.DateSummary("monthly", monthDay: 15));
        Assert.Equal("6月1日", BackupSchedule.DateSummary("yearly", yearMonth: 6, yearDay: 1));
    }
}
