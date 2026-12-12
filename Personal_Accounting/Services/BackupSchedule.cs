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

    /// <summary>是否已到该周期的第一次检查点；每个自然日/周/月/年最多补一次。</summary>
    public static bool IsDue(string mode, DateTime last, DateTime now)
    {
        if (mode is not ("daily" or "weekly" or "monthly" or "yearly")) return false;
        if (last == DateTime.MinValue) return true;
        if (now <= last) return false;

        var today = now.Date;
        var lastDate = last.Date;
        return mode switch
        {
            "daily" => today > lastDate,
            "weekly" => WeekStart(today) > WeekStart(lastDate),
            "monthly" => today.Year * 12 + today.Month > lastDate.Year * 12 + lastDate.Month,
            "yearly" => today.Year > lastDate.Year,
            _ => false,
        };
    }

    private static DateTime WeekStart(DateTime date)
    {
        var diff = ((int)date.DayOfWeek + 6) % 7; // 周一为一周起点
        return date.AddDays(-diff);
    }
}
