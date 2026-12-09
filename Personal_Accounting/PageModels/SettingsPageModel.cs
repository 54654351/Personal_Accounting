using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Personal_Accounting.PageModels;

public partial class SettingsItem : ObservableObject
{
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    public bool IsToggle { get; set; }
    public bool ShowChevron { get; set; }
    public string Key { get; set; } = "";

    /// <summary>是否是本组最后一行（用于给卡片底部圆角收口）</summary>
    public bool IsLastOfGroup { get; set; }

    /// <summary>行底分隔线：组内最后一行不画</summary>
    public bool ShowDivider => !IsLastOfGroup;

    /// <summary>行卡片圆角：组内最后一行收下方两个圆角，其余保持直角，多行拼成一张卡片</summary>
    public CornerRadius Corners => IsLastOfGroup ? new CornerRadius(0, 0, 20, 20) : new CornerRadius(0);

    [ObservableProperty] private bool boolValue;
    [ObservableProperty] private string valueText = "";

    /// <summary>由页面模型注入，供列表项直接绑定点击事件。</summary>
    public ICommand? ItemTappedCommand { get; set; }
}

public class SettingsGroup
{
    public string Title { get; set; } = "";
    public List<SettingsItem> Items { get; } = new();
}

/// <summary>分组标题行：成为卡片的上半部分（含上方两个圆角）</summary>
public class SettingsHeader
{
    public string Title { get; set; } = "";
}

/// <summary>混合行模板选择：标题行 / 设置行各用一套更轻的模板</summary>
public class SettingsRowTemplateSelector : DataTemplateSelector
{
    public DataTemplate? Header { get; set; }
    public DataTemplate? Row { get; set; }

    protected override DataTemplate OnSelectTemplate(object item, BindableObject container) =>
        item is SettingsHeader ? Header! : Row!;
}

public partial class SettingsPageModel : ObservableObject
{
    private readonly AppSettings _s;
    private bool _built;

    public SettingsPageModel(AppSettings s) => _s = s;

    /// <summary>
    /// 拍平成一个列表交给 CollectionView 虚拟化：只创建屏幕内那十来行，
    /// 页面出现时不再一次性构建近 300 个控件（真机上原本要卡 2 秒多）。
    /// </summary>
    public ObservableCollection<object> Rows { get; } = new();

    public void Load()
    {
        // 约 30 行设置，只构建一次
        if (_built) return;
        _built = true;

        var list = new List<SettingsGroup>
        {
            Make("安全设置",
                Toggle("生物解锁", "支持指纹解锁，人脸解锁等安全认证", _s.BiometricUnlock),
                Toggle("手势解锁", "绘制手势图案解锁", _s.GestureUnlock)),
            Make("多币种",
                Toggle("显示汇率显示", "自动获取汇率", _s.ShowExchangeRate),
                Toggle("备注优先显示", null, _s.NotePriority)),
            Make("分类",
                Toggle("分类精简", "分类选择更聚焦更便于分类", _s.CategoryCompact),
                Value("时间排序", "cat_sort")),
            Make("金额",
                Toggle("自动定位", "显示交易记录发生的地址", _s.AutoLocate),
                Value("金额颜色", "amount_color")),
            Make("图标",
                Tap("图标设置", "从系统应用自带图标自由更换图标", "icon"),
                Value("字体大小", "font_size"),
                Toggle("导航栏文字", null, _s.ShowNavText)),
            Make("快速操作",
                Toggle("快捷操作", "长按，快速导入等设置", _s.QuickActions),
                Value("账单月起始日", "month_start"),
                Value("日记周起始日", "week_start")),
            Make("默认账户",
                Toggle("首页预算显示", null, _s.HomeBudgetShow),
                Toggle("自动预算", "启动时自动生成下月预算", _s.AutoBudget),
                Tap("预算启动提示", null, "budget_tip")),
            Make("智能助手",
                Toggle("自动手动记账按钮", "快捷手势启动语音输入自动入账", _s.QuickRecordButton),
                Toggle("历史记录显示", "记录历史交易记录", _s.ShowHistory),
                Toggle("账户金额不记提醒", null, _s.AccountLowRemind),
                Toggle("日元无利息", null, _s.JpyNoInterest)),
            Make("桌面",
                Tap("桌面下拉快捷方式", "添加到桌面，活动和快捷方式", "desktop_shortcut")),
            Make("功能模块选择",
                Toggle("数字键盘序列", null, _s.NumberKeyboardSeq),
                Value("显示钱包设置", "wallet_show")),
            Make("悬浮窗",
                Toggle("悬浮窗功能", "智能记账", _s.FloatingWindow),
                Tap("系统下拉快捷方式", "未设置", "sys_shortcut")),
            Make("退出",
                Toggle("退出时手势模式", "需要再次认证", _s.ExitGesture),
                Tap("后台保护管理", null, "protect"),
                Tap("系统权限管理", null, "permission")),
        };

        // 拍平：每组 = 一个标题行 + 若干设置行；行与行之间靠圆角拼出一张卡片
        var rows = new List<object>(list.Count + 30);
        foreach (var group in list)
        {
            rows.Add(new SettingsHeader { Title = group.Title });
            for (var i = 0; i < group.Items.Count; i++)
            {
                group.Items[i].IsLastOfGroup = i == group.Items.Count - 1;
                rows.Add(group.Items[i]);
            }
        }

        Rows.Clear();
        foreach (var row in rows) Rows.Add(row);
    }

    private SettingsGroup Make(string title, params SettingsItem[] items)
    {
        var g = new SettingsGroup { Title = title };
        foreach (var i in items)
        {
            i.ItemTappedCommand = ItemTappedCommand;
            g.Items.Add(i);
        }
        return g;
    }

    private SettingsItem Toggle(string title, string? sub, bool val)
    {
        var implemented = ImplementedToggleKeys.Contains(title);
        return new SettingsItem
        {
            Title = title,
            Subtitle = implemented ? sub : "尚未开放，敬请期待" + (string.IsNullOrWhiteSpace(sub) ? "" : $" · {sub}"),
            IsToggle = true,
            BoolValue = val,
            Key = title,
        };
    }

    private SettingsItem Value(string title, string key) =>
        new() { Title = title, IsToggle = false, ShowChevron = true, Key = key, ValueText = ValueTextForKey(key) };

    private string ValueTextForKey(string key) => key switch
    {
        "cat_sort" => _s.CategorySort == "asc" ? "升序" : "降序",
        "amount_color" => _s.AmountColorMode == "red_green" ? "绿红" : "红绿",
        "font_size" => _s.FontSize switch { "large" => "大", "xlarge" => "特大", _ => "标准" },
        "month_start" => $"{_s.BillMonthStart}号",
        "week_start" => _s.WeekStart == "monday" ? "周一" : "周日",
        "wallet_show" => _s.WalletShow == "none" ? "不显示" : "桌面",
        _ => "",
    };

    private static readonly string[] ImplementedTapKeys =
        { "cat_sort", "amount_color", "month_start", "week_start", "wallet_show" };

    private static readonly string[] ImplementedToggleKeys =
        { "导航栏文字", "首页预算显示", "自动手动记账按钮", "历史记录显示" };

    private SettingsItem Tap(string title, string? sub, string key)
    {
        var implemented = ImplementedTapKeys.Contains(key);
        var subtitle = implemented ? sub : "尚未开放，敬请期待" + (string.IsNullOrWhiteSpace(sub) ? "" : $" · {sub}");
        return new SettingsItem
        {
            Title = title,
            Subtitle = subtitle,
            IsToggle = false,
            ShowChevron = implemented,
            Key = key,
        };
    }

    public void SetToggle(SettingsItem item)
    {
        if (!ImplementedToggleKeys.Contains(item.Key)) return;
        switch (item.Key)
        {
            case "生物解锁": _s.BiometricUnlock = item.BoolValue; break;
            case "手势解锁": _s.GestureUnlock = item.BoolValue; break;
            case "显示汇率显示": _s.ShowExchangeRate = item.BoolValue; break;
            case "备注优先显示": _s.NotePriority = item.BoolValue; break;
            case "分类精简": _s.CategoryCompact = item.BoolValue; break;
            case "自动定位": _s.AutoLocate = item.BoolValue; break;
            case "导航栏文字": _s.ShowNavText = item.BoolValue; break;
            case "快捷操作": _s.QuickActions = item.BoolValue; break;
            case "首页预算显示": _s.HomeBudgetShow = item.BoolValue; break;
            case "自动预算": _s.AutoBudget = item.BoolValue; break;
            case "自动手动记账按钮": _s.QuickRecordButton = item.BoolValue; break;
            case "历史记录显示": _s.ShowHistory = item.BoolValue; break;
            case "账户金额不记提醒": _s.AccountLowRemind = item.BoolValue; break;
            case "日元无利息": _s.JpyNoInterest = item.BoolValue; break;
            case "数字键盘序列": _s.NumberKeyboardSeq = item.BoolValue; break;
            case "悬浮窗功能": _s.FloatingWindow = item.BoolValue; break;
            case "退出时手势模式": _s.ExitGesture = item.BoolValue; break;
        }
    }

    [RelayCommand]
    public async Task ItemTappedAsync(SettingsItem? item)
    {
        if (item == null) return;
        switch (item.Key)
        {
            case "cat_sort":
                {
                    var c = await Shell.Current.DisplayActionSheet("时间排序", "取消", null, "降序", "升序");
                    if (c == "降序" || c == "升序") { _s.CategorySort = c == "降序" ? "desc" : "asc"; item.ValueText = c; }
                    break;
                }
            case "amount_color":
                {
                    var c = await Shell.Current.DisplayActionSheet("金额颜色", "取消", null, "红绿", "绿红");
                    if (c == "红绿" || c == "绿红") { _s.AmountColorMode = c == "红绿" ? "green_red" : "red_green"; item.ValueText = c; }
                    break;
                }
            case "font_size":
                {
                    var c = await Shell.Current.DisplayActionSheet("字体大小", "取消", null, "标准", "大", "特大");
                    var map = new Dictionary<string, string> { ["标准"] = "standard", ["大"] = "large", ["特大"] = "xlarge" };
                    if (c != null && map.TryGetValue(c, out var v)) { _s.FontSize = v; item.ValueText = c; }
                    break;
                }
            case "month_start":
                {
                    var days = Enumerable.Range(1, 28).Select(n => $"{n}号").ToArray();
                    var c = await Shell.Current.DisplayActionSheet("账单月起始日", "取消", null, days);
                    if (!string.IsNullOrEmpty(c) && c != "取消" && int.TryParse(c.TrimEnd('号'), out var n))
                    { _s.BillMonthStart = n; item.ValueText = c; }
                    break;
                }
            case "week_start":
                {
                    var c = await Shell.Current.DisplayActionSheet("日记周起始日", "取消", null, "周日", "周一");
                    if (c == "周日" || c == "周一") { _s.WeekStart = c == "周日" ? "sunday" : "monday"; item.ValueText = c; }
                    break;
                }
            case "wallet_show":
                {
                    var c = await Shell.Current.DisplayActionSheet("显示钱包设置", "取消", null, "桌面", "不显示");
                    if (c == "桌面" || c == "不显示") { _s.WalletShow = c == "桌面" ? "desktop" : "none"; item.ValueText = c; }
                    break;
                }
            default:
                await CommunityToolkit.Maui.Alerts.Toast.Make($"{item.Title}：尚未开放，敬请期待").Show();
                break;
        }
    }
}
