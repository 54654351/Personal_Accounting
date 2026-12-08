using System.Globalization;

namespace Personal_Accounting.Utilities;

/// <summary>公历转农历、节气（纯本地计算）</summary>
public static class LunarHelper
{
    private static readonly ChineseLunisolarCalendar Calendar = new();
    private static readonly string[] MonthNames = { "", "正", "二", "三", "四", "五", "六", "七", "八", "九", "十", "冬", "腊" };
    private static readonly string[] DayNames =
    {
        "", "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
        "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
        "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
    };

    private static readonly string[] SolarTerms =
    {
        "小寒", "大寒", "立春", "雨水", "惊蛰", "春分", "清明", "谷雨", "立夏", "小满", "芒种", "夏至",
        "小暑", "大暑", "立秋", "处暑", "白露", "秋分", "寒露", "霜降", "立冬", "小雪", "大雪", "冬至"
    };

    // 21 世纪节气系数（2000-2099）
    private static readonly double[] TermConst =
    {
        5.4055, 20.12, 3.87, 18.73, 5.63, 20.646, 4.81, 20.1, 5.52, 21.04, 5.678, 21.37,
        7.108, 22.83, 7.5, 23.13, 7.646, 23.042, 8.318, 23.438, 7.438, 22.36, 7.18, 21.94
    };

    /// <summary>农历文本，如「冬月十三」「闰四月初一」；节气日返回节气名</summary>
    public static string GetLunarText(DateTime date)
    {
        var term = GetSolarTerm(date);
        if (term != null) return term;

        try
        {
            if (date.Year < 1901 || date.Year > 2100) return "";
            var year = Calendar.GetYear(date);
            var month = Calendar.GetMonth(date);
            var day = Calendar.GetDayOfMonth(date);
            var leapMonth = Calendar.GetLeapMonth(year);

            var isLeap = false;
            if (leapMonth > 0)
            {
                if (month == leapMonth)
                {
                    isLeap = true;
                    month -= 1;
                }
                else if (month > leapMonth)
                {
                    month -= 1;
                }
            }

            if (month < 1) month = 1;
            if (month > 12) month = 12;
            if (day < 1) day = 1;
            if (day > 30) day = 30;

            return (isLeap ? "闰" : "") + MonthNames[month] + "月" + DayNames[day];
        }
        catch
        {
            return "";
        }
    }

    /// <summary>日历格用短文本：初一显示月份，其余显示日名，节气显示节气</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, string> ShortTextCache = new();

    public static string GetShortLunarText(DateTime date)
    {
        // 相邻月份的格子会重叠，缓存后翻月不必重复换算
        var key = date.Year * 10000 + date.Month * 100 + date.Day;
        if (ShortTextCache.TryGetValue(key, out var cached)) return cached;

        var text = GetLunarText(date);
        string result;
        if (string.IsNullOrEmpty(text)) result = "";
        else if (text.Length <= 2) result = text; // 节气
        else
        {
            var index = text.IndexOf('月');
            if (index < 0) result = text;
            else
            {
                var day = text[(index + 1)..];
                // 初一显示月份（如「冬月」「腊月」），其余只显示日名
                result = day == "初一" ? text[..(index + 1)] : day;
            }
        }

        ShortTextCache[key] = result;
        return result;
    }

    /// <summary>当天为节气则返回节气名，否则 null</summary>
    public static string? GetSolarTerm(DateTime date)
    {
        if (date.Year < 2000 || date.Year > 2099) return null;

        var y = date.Year % 100;
        var monthIndex = date.Month - 1;
        for (var i = 0; i < 2; i++)
        {
            var termIndex = monthIndex * 2 + i;
            var day = (int)(y * 0.2422 + TermConst[termIndex]) - (y - 1) / 4;
            if (day == date.Day) return SolarTerms[termIndex];
        }

        return null;
    }
}
