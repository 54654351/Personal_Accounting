using Microsoft.Maui.Storage;

namespace Personal_Accounting.Services;

/// <summary>
/// 供静态工具类（RecordMapper / AmountColorConverter 等）读取的显示偏好。
/// 列表项由纯静态映射生成、不经过 DI，集中从这里读 Preferences，
/// 避免为了拿一个布尔值改动每个调用点的构造与签名。
///
/// 值按 <see cref="AppSettings.UiVersion"/> 缓存：设置变更后自增版本号，
/// 下一次读取自动重算；否则大列表（搜索最多 3000 条）每条都要读几次 Preferences。
/// 键名与 <see cref="AppSettings"/> 保持一致。
/// </summary>
public static class DisplayPreferences
{
    private static int _cachedVersion = int.MinValue;
    private static bool _notePriority;
    private static bool _categoryCompact;
    private static double _titleFontSize;
    private static double _noteFontSize;
    private static string _expenseColor = "";
    private static string _incomeColor = "";

    /// <summary>有备注时，列表主行显示备注、副行显示分类名</summary>
    public static bool NotePriority { get { Ensure(); return _notePriority; } }

    /// <summary>记账时只选一级分类（隐藏二级分类网格）</summary>
    public static bool CategoryCompact { get { Ensure(); return _categoryCompact; } }

    /// <summary>账单列表主标题字号</summary>
    public static double TitleFontSize { get { Ensure(); return _titleFontSize; } }

    /// <summary>账单列表副行字号</summary>
    public static double NoteFontSize { get { Ensure(); return _noteFontSize; } }

    /// <summary>支出金额颜色（跟随「金额颜色」设置）</summary>
    public static string ExpenseColor { get { Ensure(); return _expenseColor; } }

    /// <summary>收入金额颜色（跟随「金额颜色」设置）</summary>
    public static string IncomeColor { get { Ensure(); return _incomeColor; } }

    private static void Ensure()
    {
        var version = AppSettings.UiVersion;
        if (_cachedVersion == version) return;
        _cachedVersion = version;

        _notePriority = Preferences.Default.Get("set_note_priority", false);
        _categoryCompact = Preferences.Default.Get("set_cat_compact", false);

        var fontSize = Preferences.Default.Get("set_font_size", "standard");
        _titleFontSize = fontSize switch { "large" => 16, "xlarge" => 18, _ => 14 };
        _noteFontSize = fontSize switch { "large" => 12.5, "xlarge" => 14, _ => 11 };

        var mode = Preferences.Default.Get("set_amount_color", "green_red");
        _expenseColor = Personal_Accounting.Utilities.AmountColors.Expense(mode);
        _incomeColor = Personal_Accounting.Utilities.AmountColors.Income(mode);
    }
}
