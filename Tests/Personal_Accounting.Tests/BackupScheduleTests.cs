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
}
