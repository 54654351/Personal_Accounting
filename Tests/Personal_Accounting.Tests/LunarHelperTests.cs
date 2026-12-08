using Personal_Accounting.Utilities;
using Xunit;

namespace Personal_Accounting.Tests;

public class LunarHelperTests
{
    [Theory]
    [InlineData(2026, 12, 9, "冬月")]   // 冬月初一：日历格子要显示月份
    [InlineData(2027, 1, 8, "腊月")]    // 腊月初一
    [InlineData(2026, 12, 22, "冬至")]  // 节气优先于农历日
    [InlineData(2026, 12, 8, "三十")]   // 非初一只显示日名
    [InlineData(2026, 12, 20, "十二")]
    public void ShortLunarText_MatchesCalendarCellExpectation(int year, int month, int day, string expected)
    {
        var text = LunarHelper.GetShortLunarText(new DateTime(year, month, day));
        Assert.Equal(expected, text);
    }
}
