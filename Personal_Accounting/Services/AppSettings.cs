using Microsoft.Maui.Storage;

namespace Personal_Accounting.Services;

/// <summary>轻量设置存储（Preferences），保存昵称、主题、隐藏金额、当前账本等</summary>
public class AppSettings
{
    private const string KeyLedger = "current_ledger_id";
    private const string KeyNickname = "nickname";
    private const string KeyHideAmount = "hide_amount";
    private const string KeyTheme = "app_theme";
    private const string KeyHintDismissed = "asset_hint_dismissed";

    public long CurrentLedgerId
    {
        get => Preferences.Default.Get(KeyLedger, 0L);
        set => Preferences.Default.Set(KeyLedger, value);
    }

    public string Nickname
    {
        get => Preferences.Default.Get(KeyNickname, "我爱记账");
        set => Preferences.Default.Set(KeyNickname, value);
    }

    public bool HideAmount
    {
        get => Preferences.Default.Get(KeyHideAmount, false);
        set => Preferences.Default.Set(KeyHideAmount, value);
    }

    public string ThemeRaw
    {
        get => Preferences.Default.Get(KeyTheme, "system");
        set => Preferences.Default.Set(KeyTheme, value);
    }

    public AppTheme Theme => ThemeRaw switch
    {
        "light" => AppTheme.Light,
        "dark" => AppTheme.Dark,
        // 定时切换：浅色时段内为浅色，其余时间为深色
        "auto" => IsLightTime(DateTime.Now) ? AppTheme.Light : AppTheme.Dark,
        _ => AppTheme.Unspecified,
    };

    /// <summary>浅色时段开始时间 HH:mm（定时主题用）。</summary>
    public string ThemeLightStart
    {
        get => Preferences.Default.Get("theme_light_start", "08:00");
        set => Preferences.Default.Set("theme_light_start", value);
    }

    /// <summary>浅色时段结束时间 HH:mm；若开始晚于结束则视为跨午夜。</summary>
    public string ThemeLightEnd
    {
        get => Preferences.Default.Get("theme_light_end", "21:00");
        set => Preferences.Default.Set("theme_light_end", value);
    }

    /// <summary>当前时刻是否处于浅色时段。</summary>
    public bool IsLightTime(DateTime now) => IsLightTime(now, ThemeLightStart, ThemeLightEnd);

    public static bool IsLightTime(DateTime now, string start, string end)
    {
        if (!TimeSpan.TryParse(start, out var s) || !TimeSpan.TryParse(end, out var e)) return true;
        if (s == e) return true; // 两端相同视为全天浅色
        var t = now.TimeOfDay;
        return s < e ? t >= s && t < e : t >= s || t < e;
    }

    public void SetTheme(string raw)
    {
        ThemeRaw = raw;
        Application.Current!.UserAppTheme = Theme;
    }

    public string ThemeDisplay => ThemeRaw switch
    {
        "light" => "浅色",
        "dark" => "深色",
        "auto" => $"定时 {ThemeLightStart}-{ThemeLightEnd} 浅色",
        _ => "跟随系统"
    };

    public bool AssetHintDismissed
    {
        get => Preferences.Default.Get(KeyHintDismissed, false);
        set => Preferences.Default.Set(KeyHintDismissed, value);
    }

    // ==================== 更多设置 ====================

    // 安全设置
    public bool BiometricUnlock { get => G("set_biometric", false); set => S("set_biometric", value); }
    public bool GestureUnlock { get => G("set_gesture", false); set => S("set_gesture", value); }
    /// <summary>是否已设置文件加密密码（口令本身存在 SecureStorage，这里只存状态供设置页同步展示）。</summary>
    public bool FilePasswordSet { get => G("set_file_pwd", false); set => S("set_file_pwd", value); }

    // 多币种
    public bool ShowExchangeRate { get => G("set_rate", false); set => S("set_rate", value); }
    public bool NotePriority { get => G("set_note_priority", false); set => S("set_note_priority", value); }

    // 分类
    public bool CategoryCompact { get => G("set_cat_compact", false); set => S("set_cat_compact", value); }
    public string CategorySort { get => G("set_cat_sort", "desc"); set => S("set_cat_sort", value); }

    // 金额
    public bool AutoLocate { get => G("set_locate", false); set => S("set_locate", value); }
    public string AmountColorMode { get => G("set_amount_color", "green_red"); set => S("set_amount_color", value); }

    // 图标 / 显示
    public string AppIcon { get => G("set_icon", "default"); set => S("set_icon", value); }
    public string FontSize { get => G("set_font_size", "standard"); set => S("set_font_size", value); }
    public bool ShowNavText { get => G("set_nav_text", true); set => S("set_nav_text", value); }

    // 快速操作
    public int BillMonthStart { get => G("set_month_start", 1); set => S("set_month_start", value); }
    public string WeekStart { get => G("set_week_start", "sunday"); set => S("set_week_start", value); }
    public bool QuickActions { get => G("set_quick", true); set => S("set_quick", value); }

    // 默认账户 / 预算
    public bool AutoBudget { get => G("set_auto_budget", false); set => S("set_auto_budget", value); }
    /// <summary>启动时提醒本月预算状态</summary>
    public bool BudgetTipEnabled { get => G("set_budget_tip", false); set => S("set_budget_tip", value); }

    // 智能助手
    public bool QuickRecordButton { get => G("set_quick_record", true); set => S("set_quick_record", value); }
    public bool ShowHistory { get => G("set_history", true); set => S("set_history", value); }
    public bool AccountLowRemind { get => G("set_low_remind", false); set => S("set_low_remind", value); }
    public bool JpyNoInterest { get => G("set_jpy", false); set => S("set_jpy", value); }

    // 功能模块 / 悬浮窗
    public bool NumberKeyboardSeq { get => G("set_kb_seq", false); set => S("set_kb_seq", value); }
    public string WalletShow { get => G("set_wallet_show", "desktop"); set => S("set_wallet_show", value); }
    public bool FloatingWindow { get => G("set_float", false); set => S("set_float", value); }
    /// <summary>退出时提示：主页按一次返回键提示“再按一次退出”，两次内退出；关闭则一次返回键回到桌面。</summary>
    public bool ExitConfirm { get => G("set_exit_confirm", true); set => S("set_exit_confirm", value); }

    // ==================== 数据备份 ====================
    public bool CloudBackupEnabled { get => G("bk_cloud", false); set => S("bk_cloud", value); }
    public bool MultiDevice { get => G("bk_multi", false); set => S("bk_multi", value); }
    public bool AttachmentAutoUpload { get => G("bk_attach", false); set => S("bk_attach", value); }
    public bool LocalAutoBackup { get => G("bk_local_auto", false); set => S("bk_local_auto", value); }
    public DateTime LastAutoBackupAt { get => G("bk_last_auto", DateTime.MinValue); set => S("bk_last_auto", value); }
    /// <summary>按日期定时备份频率：off / daily / weekly / monthly / yearly。</summary>
    public string ScheduleBackupMode { get => G("bk_schedule_mode", "off"); set => S("bk_schedule_mode", value); }
    /// <summary>每周备份日：周一=1，周日=7。</summary>
    public int ScheduleBackupWeekDay { get => G("bk_schedule_week_day", 1); set => S("bk_schedule_week_day", value); }
    /// <summary>每月备份日：1~31；当月没有该日时在月末执行。</summary>
    public int ScheduleBackupMonthDay { get => G("bk_schedule_month_day", 1); set => S("bk_schedule_month_day", value); }
    /// <summary>每年备份月份：1~12。</summary>
    public int ScheduleBackupYearMonth { get => G("bk_schedule_year_month", 1); set => S("bk_schedule_year_month", value); }
    /// <summary>每年备份日：1~31；指定月份没有该日时在该月月末执行。</summary>
    public int ScheduleBackupYearDay { get => G("bk_schedule_year_day", 1); set => S("bk_schedule_year_day", value); }
    /// <summary>定时备份保留份数（超过后自动删除最旧的定时备份）。</summary>
    public int ScheduleBackupKeep { get => G("bk_schedule_keep", 10); set => S("bk_schedule_keep", value); }
    public DateTime LastScheduleBackupAt { get => G("bk_schedule_last", DateTime.MinValue); set => S("bk_schedule_last", value); }
    /// <summary>Android SAF 目录授权 Uri（content://...）；非 Android 为空。</summary>
    public string BackupTreeUri { get => G("bk_tree_uri", ""); set => S("bk_tree_uri", value); }
    public bool WebDavAutoBackup { get => G("bk_webdav_auto", false); set => S("bk_webdav_auto", value); }
    public string BackupPath { get => G("bk_path", ""); set => S("bk_path", value); }
    public int DailyBackupLimit { get => G("bk_daily_limit", 0); set => S("bk_daily_limit", value); } // 0=无限制
    public string WebDavConfig { get => G("bk_webdav_cfg", ""); set => S("bk_webdav_cfg", value); }

    /// <summary>
    /// 界面类设置的版本号。任何影响列表渲染的设置变更后自增，
    /// 列表页把 UiVersion 并入缓存指纹，从而在返回页面时重建，而不是沿用旧控件。
    /// </summary>
    public static int UiVersion { get; private set; }
    public static void BumpUiVersion() => UiVersion++;

    private static bool G(string key, bool def) => Preferences.Default.Get(key, def);
    private static void S(string key, bool value) => Preferences.Default.Set(key, value);
    private static string G(string key, string def) => Preferences.Default.Get(key, def);
    private static void S(string key, string value) => Preferences.Default.Set(key, value);
    private static int G(string key, int def) => Preferences.Default.Get(key, def);
    private static void S(string key, int value) => Preferences.Default.Set(key, value);
    private static DateTime G(string key, DateTime def) => Preferences.Default.Get(key, def);
    private static void S(string key, DateTime value) => Preferences.Default.Set(key, value);
}
