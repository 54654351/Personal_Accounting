using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class SettingsItem : ObservableObject
{
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    public bool IsToggle { get; set; }
    public bool ShowChevron { get; set; }
    public string Key { get; set; } = "";

    /// <summary>不可用说明行用小灰字显示（点击仍可弹出原因说明），可操作项用大黑字</summary>
    public bool IsOperable { get; set; } = true;

    /// <summary>是否是本组最后一行（用于给卡片底部圆角收口）</summary>
    public bool IsLastOfGroup { get; set; }

    /// <summary>行底分隔线：组内最后一行不画</summary>
    public bool ShowDivider => !IsLastOfGroup;

    /// <summary>行卡片圆角：组内最后一行收下方两个圆角，其余保持直角，多行拼成一张卡片</summary>
    public CornerRadius Corners => IsLastOfGroup ? new CornerRadius(0, 0, 20, 20) : new CornerRadius(0);

    [ObservableProperty] private bool boolValue;
    [ObservableProperty] private string valueText = "";

    /// <summary>
    /// 上一次已写入 Preferences 的开关值。Switch 在数据绑定时也会触发 Toggled，
    /// 用它可以把「初次绑定产生的伪事件」过滤掉，避免进设置页就写一遍偏好、把列表缓存全部打脏。
    /// </summary>
    public bool LastSavedBoolValue { get; set; }

    /// <summary>验证取消后通知 Switch 恢复到 LastSavedBoolValue 对应的视觉状态。</summary>
    public void RefreshBoolValue() => OnPropertyChanged(nameof(BoolValue));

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

/// <summary>混合行模板选择：标题行 / 开关行 / 点击行各用一套更轻的模板</summary>
public class SettingsRowTemplateSelector : DataTemplateSelector
{
    public DataTemplate? Header { get; set; }
    public DataTemplate? Toggle { get; set; }
    public DataTemplate? Row { get; set; }

    protected override DataTemplate OnSelectTemplate(object item, BindableObject container) => item switch
    {
        SettingsHeader => Header!,
        SettingsItem { IsToggle: true } => Toggle!,
        _ => Row!,
    };
}

public partial class SettingsPageModel : ObservableObject
{
    private readonly AppSettings _s;
    private readonly IAppLockService _appLock;
    private readonly AppLockGuard _lockGuard;
    private bool _built;
    private bool _securityPromptBusy;
    private int _builtUiVersion = int.MinValue;

    public SettingsPageModel(AppSettings s, IAppLockService appLock, AppLockGuard lockGuard)
    {
        _s = s;
        _appLock = appLock;
        _lockGuard = lockGuard;
    }

    /// <summary>
    /// 拍平成一个列表交给 CollectionView 虚拟化：只创建屏幕内那十来行，
    /// 页面出现时不再一次性构建近 300 个控件（真机上原本要卡 2 秒多）。
    /// 整体替换而非 Clear 后逐条 Add，避免一次重建触发几十次集合通知、列表反复重排。
    /// </summary>
    [ObservableProperty] private IReadOnlyList<object> rows = Array.Empty<object>();

    /// <summary>
    /// 需要系统级能力或外部服务、当前版本确实无法落地的功能。
    /// 这些项不显示成「能拨的开关」，而是点击后解释原因的说明行，避免做成假开关。
    /// key 同时兼容 Toggle 的中文标题与 Tap 的英文 key。
    /// </summary>
    private static readonly Dictionary<string, string> Unavailable = new()
    {
        ["手势解锁"] = "需要新增独立手势锁屏页与手势密码；当前可使用系统指纹、人脸、锁屏密码或图案",
        ["自动定位"] = "需要定位权限与地址解析服务，当前版本未支持",
        ["日元无利息"] = "外币账户暂不支持单独计息，当前仅按记账时的汇率折算",
        ["悬浮窗功能"] = "需要系统悬浮窗权限与常驻后台服务，当前版本未支持",
        ["icon"] = "动态更换应用图标需要系统级 alias 配置，当前版本未支持",
        ["desktop_shortcut"] = "创建桌面快捷方式需要系统权限，当前版本未支持",
        ["sys_shortcut"] = "系统下拉快捷磁贴需要系统级扩展能力，当前版本未支持",
    };

    public void Load()
    {
        // 约 30 行设置，只构建一次；但界面类设置（Preferences）在别处被改动后需要重建，
        // 否则页面实例复用会让开关值/当前值停留在上一次进入时的旧值。
        var uiVersion = AppSettings.UiVersion;
        if (_built && _builtUiVersion == uiVersion) return;
        _built = true;
        _builtUiVersion = uiVersion;

        var list = new List<SettingsGroup>
        {
            Make("安全设置",
                Tap("文件加密密码", "导出与备份文件使用该密码加密", "file_password"),
                Toggle("生物解锁", "启动和回到应用时验证指纹、人脸、锁屏密码或图案", _s.BiometricUnlock),
                Toggle("手势解锁", "绘制手势图案解锁", _s.GestureUnlock)),
            Make("多币种",
                Tap("汇率设置", "离线手动维护常用币种与汇率，不联网", "currency_rates"),
                Toggle("显示折算金额", "账单详情显示外币折算成人民币的金额", _s.ShowExchangeRate),
                Toggle("备注优先显示", "账单列表优先显示备注内容", _s.NotePriority)),
            Make("分类",
                Toggle("分类精简", "记账时只显示一级分类", _s.CategoryCompact),
                Value("时间排序", "cat_sort", "分类按创建时间排列")),
            Make("金额",
                Toggle("自动定位", "显示交易记录发生的地址", _s.AutoLocate),
                Value("金额颜色", "amount_color", "支出 / 收入金额的配色")),
            Make("图标",
                Tap("图标设置", "从系统应用自带图标自由更换图标", "icon"),
                Value("字体大小", "font_size", "账单列表文字的字号"),
                Toggle("导航栏文字", "底部导航文字，切换后立即生效", _s.ShowNavText)),
            Make("快速操作",
                Toggle("快捷操作", "长按悬浮按钮语音快速记账", _s.QuickActions),
                Value("账单月起始日", "month_start", "月度统计的起始日"),
                Value("日记周起始日", "week_start", "周统计的起始日")),
            Make("默认账户",
                Tap("首页数据显示", "设置首页汇总卡显示的四项数据", "home_stats"),
                Toggle("自动预算", "启动时按本月预算生成下月预算", _s.AutoBudget),
                Tap("预算启动提示", "启动应用时提醒本月预算状态", "budget_tip")),
            Make("智能助手",
                Toggle("自动手动记账按钮", "显示首页悬浮记账按钮", _s.QuickRecordButton),
                Toggle("历史记录显示", "搜索页显示历史搜索词", _s.ShowHistory),
                Toggle("账户金额不记提醒", "账户余额为负时在资产页提示", _s.AccountLowRemind),
                Toggle("日元无利息", null, _s.JpyNoInterest)),
            Make("桌面",
                Tap("桌面下拉快捷方式", "添加到桌面，活动和快捷方式", "desktop_shortcut")),
            Make("功能模块选择",
                Toggle("数字键盘序列", "切换记账键盘 1-9 的排列方向", _s.NumberKeyboardSeq),
                Value("显示钱包设置", "wallet_show", "资产页账户列表的显示方式")),
            Make("悬浮窗",
                Toggle("悬浮窗功能", "智能记账", _s.FloatingWindow),
                Tap("系统下拉快捷方式", "未设置", "sys_shortcut")),
            Make("退出",
                Toggle("退出时提示", "点击返回键退出应用时，需要再次点击确认", _s.ExitConfirm),
                Tap("后台保护管理", "打开系统应用设置，配置后台运行", "protect"),
                Tap("系统权限管理", "打开系统应用设置，查看权限", "permission")),
        };

        // 拍平：每组 = 一个标题行 + 若干设置行；行与行之间靠圆角拼出一张卡片
        var flat = new List<object>(list.Count + 30);
        foreach (var group in list)
        {
            flat.Add(new SettingsHeader { Title = group.Title });
            for (var i = 0; i < group.Items.Count; i++)
            {
                group.Items[i].IsLastOfGroup = i == group.Items.Count - 1;
                flat.Add(group.Items[i]);
            }
        }

        Rows = flat;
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

    /// <summary>不可用项渲染成「点击看原因」的说明行：小灰字、无箭头，不提供能拨却没效果的开关</summary>
    private static SettingsItem InfoRow(string title, string key, string reason) =>
        new() { Title = title, Subtitle = reason, IsToggle = false, ShowChevron = false, Key = key, IsOperable = false };

    private SettingsItem Toggle(string title, string? sub, bool val)
    {
        if (Unavailable.TryGetValue(title, out var reason)) return InfoRow(title, title, reason);
        return new SettingsItem
        {
            Title = title,
            Subtitle = sub,
            IsToggle = true,
            BoolValue = val,
            LastSavedBoolValue = val,
            Key = title,
        };
    }

    private SettingsItem Value(string title, string key, string? sub) =>
        new()
        {
            Title = title,
            Subtitle = sub,
            IsToggle = false,
            ShowChevron = true,
            Key = key,
            ValueText = ValueTextForKey(key),
        };

    private string ValueTextForKey(string key) => key switch
    {
        "cat_sort" => _s.CategorySort == "asc" ? "按时间升序" : "自定义排序",
        "amount_color" => _s.AmountColorMode == "red_green" ? "绿红" : "红绿",
        "font_size" => _s.FontSize switch { "large" => "大", "xlarge" => "特大", _ => "标准" },
        "month_start" => $"{_s.BillMonthStart}号",
        "week_start" => _s.WeekStart == "monday" ? "周一" : "周日",
        "wallet_show" => _s.WalletShow == "none" ? "不显示" : "显示",
        "budget_tip" => _s.BudgetTipEnabled ? "已开启" : "已关闭",
        "file_password" => _s.FilePasswordSet ? "已设置" : "未设置",
        "currency_rates" => $"启用 {CurrencyService.Enabled.Count} 种",
        _ => "",
    };

    private SettingsItem Tap(string title, string? sub, string key)
    {
        if (Unavailable.TryGetValue(key, out var reason)) return InfoRow(title, key, reason);
        return new SettingsItem
        {
            Title = title,
            Subtitle = sub,
            IsToggle = false,
            ShowChevron = true,
            Key = key,
            ValueText = ValueTextForKey(key),
        };
    }

    /// <summary>
    /// 保存开关状态。此前这里有一行 ImplementedToggleKeys 白名单，
    /// 会把 13 个开关直接 return 掉 —— 界面上能拨、实际不保存。现已移除。
    /// </summary>
    public async Task SetToggleAsync(SettingsItem item)
    {
        // 过滤 Switch 初次绑定 / 值未真正变化时的 Toggled 事件
        if (item.LastSavedBoolValue == item.BoolValue) return;

        // 应用锁属于安全开关：开启前确认设备已具备系统验证方式，关闭前必须再次验证本人。
        if (item.Key == "生物解锁")
        {
            if (_securityPromptBusy)
            {
                RevertToggle(item);
                return;
            }

            _securityPromptBusy = true;
            try
            {
                await ToggleBiometricAsync(item);
            }
            finally
            {
                _securityPromptBusy = false;
            }
            return;
        }

        item.LastSavedBoolValue = item.BoolValue;

        switch (item.Key)
        {
            case "备注优先显示": _s.NotePriority = item.BoolValue; break;
            case "分类精简": _s.CategoryCompact = item.BoolValue; break;
            case "导航栏文字":
                _s.ShowNavText = item.BoolValue;
                if (Shell.Current is Personal_Accounting.AppShell shell)
                    shell.ApplyNavText(item.BoolValue);
                break;
            case "快捷操作": _s.QuickActions = item.BoolValue; break;
            case "自动预算": _s.AutoBudget = item.BoolValue; break;
            case "自动手动记账按钮": _s.QuickRecordButton = item.BoolValue; break;
            case "历史记录显示": _s.ShowHistory = item.BoolValue; break;
            case "账户金额不记提醒": _s.AccountLowRemind = item.BoolValue; break;
            case "数字键盘序列": _s.NumberKeyboardSeq = item.BoolValue; break;

            // 以下为保留偏好值的项（当前不驱动界面，但拨动会真实写入 Preferences）
            case "手势解锁": _s.GestureUnlock = item.BoolValue; break;
            case "显示折算金额": _s.ShowExchangeRate = item.BoolValue; break;
            case "自动定位": _s.AutoLocate = item.BoolValue; break;
            case "日元无利息": _s.JpyNoInterest = item.BoolValue; break;
            case "悬浮窗功能": _s.FloatingWindow = item.BoolValue; break;
            case "退出时提示": _s.ExitConfirm = item.BoolValue; break;
        }
        // UI 类设置变了，通知列表页重建（字号、备注优先、钱包显示等）
        AppSettings.BumpUiVersion();
    }

    /// <summary>应用锁开关：先检查系统能力，开启/关闭都必须通过一次本人验证。</summary>
    private async Task ToggleBiometricAsync(SettingsItem item)
    {
        var enable = item.BoolValue;
        var available = await _appLock.CheckAvailableAsync();
        if (enable && !available.IsVerified)
        {
            RevertToggle(item);
            await Shell.Current.DisplayAlert("无法开启应用锁", available.Message, "好");
            return;
        }

        // 系统凭证已被删除 / 硬件已不存在时，不可能再完成验证；
        // 用户已经通过当前这一次解锁进入设置，允许直接关闭失效的应用锁，避免卡死。
        if (!enable && available.Status == AppAuthStatus.NotConfigured)
        {
            item.LastSavedBoolValue = false;
            _s.BiometricUnlock = false;
            AppSettings.BumpUiVersion();
            await UiFeedback.ToastAsync("系统验证已不可用，应用锁已关闭");
            return;
        }

        var reason = enable ? "验证身份以开启应用锁" : "验证身份以关闭应用锁";
        var result = await _lockGuard.AuthenticateAsync(reason);
        if (!result.IsVerified)
        {
            RevertToggle(item);
            if (result.Status != AppAuthStatus.Canceled)
                await Shell.Current.DisplayAlert("验证未通过", result.Message, "好");
            return;
        }

        item.LastSavedBoolValue = item.BoolValue;
        _s.BiometricUnlock = enable;
        if (enable) _lockGuard.MarkUnlocked();
        AppSettings.BumpUiVersion();
        await UiFeedback.ToastAsync(enable ? "应用锁已开启，启动和回到应用时需要验证" : "应用锁已关闭");
    }

    /// <summary>验证取消 / 失败后把 Switch 恢复到已保存的状态。</summary>
    private void RevertToggle(SettingsItem item)
    {
        item.BoolValue = item.LastSavedBoolValue;
        // OneWay 绑定下手动触发一次属性变更，确保 Switch 视觉位置同步回滚。
        item.RefreshBoolValue();
    }

    [RelayCommand]
    public async Task ItemTappedAsync(SettingsItem? item)
    {
        if (item == null) return;
        // 开关行由 Switch.Toggled → SetToggle 处理；整行的 Tap 不应再弹「尚未开放」
        if (item.IsToggle) return;
        switch (item.Key)
        {
            case "cat_sort":
                {
                    var c = await Shell.Current.DisplayActionSheet("分类排列方式", "取消", null, "自定义排序", "按时间升序");
                    if (c == "自定义排序" || c == "按时间升序")
                    {
                        _s.CategorySort = c == "自定义排序" ? "desc" : "asc";
                        item.ValueText = c;
                        AppSettings.BumpUiVersion();
                    }
                    break;
                }
            case "amount_color":
                {
                    var c = await Shell.Current.DisplayActionSheet("金额颜色", "取消", null, "红绿", "绿红");
                    if (c == "红绿" || c == "绿红")
                    {
                        _s.AmountColorMode = c == "红绿" ? "green_red" : "red_green";
                        item.ValueText = c;
                        AppSettings.BumpUiVersion();
                    }
                    break;
                }
            case "font_size":
                {
                    var c = await Shell.Current.DisplayActionSheet("字体大小", "取消", null, "标准", "大", "特大");
                    var map = new Dictionary<string, string> { ["标准"] = "standard", ["大"] = "large", ["特大"] = "xlarge" };
                    if (c != null && map.TryGetValue(c, out var v))
                    {
                        _s.FontSize = v;
                        item.ValueText = c;
                        AppSettings.BumpUiVersion();
                    }
                    break;
                }
            case "month_start":
                {
                    var days = Enumerable.Range(1, 28).Select(n => $"{n}号").ToArray();
                    var c = await Shell.Current.DisplayActionSheet("账单月起始日", "取消", null, days);
                    if (!string.IsNullOrEmpty(c) && c != "取消" && int.TryParse(c.TrimEnd('号'), out var n))
                    {
                        _s.BillMonthStart = n;
                        item.ValueText = c;
                        AppSettings.BumpUiVersion();
                    }
                    break;
                }
            case "week_start":
                {
                    var c = await Shell.Current.DisplayActionSheet("日记周起始日", "取消", null, "周日", "周一");
                    if (c == "周日" || c == "周一")
                    {
                        _s.WeekStart = c == "周日" ? "sunday" : "monday";
                        item.ValueText = c;
                        AppSettings.BumpUiVersion();
                    }
                    break;
                }
            case "wallet_show":
                {
                    var c = await Shell.Current.DisplayActionSheet("显示钱包设置", "取消", null, "显示", "不显示");
                    if (c == "显示" || c == "不显示")
                    {
                        _s.WalletShow = c == "显示" ? "desktop" : "none";
                        item.ValueText = c;
                        AppSettings.BumpUiVersion();
                    }
                    break;
                }
            case "budget_tip":
                {
                    var c = await Shell.Current.DisplayActionSheet("预算启动提示", "取消", null, "开启提醒", "关闭提醒");
                    if (c == "开启提醒" || c == "关闭提醒")
                    {
                        _s.BudgetTipEnabled = c == "开启提醒";
                        item.ValueText = ValueTextForKey("budget_tip");
                        await UiFeedback.ToastAsync(
                            _s.BudgetTipEnabled ? "已开启预算启动提示" : "已关闭预算启动提示");
                    }
                    break;
                }
            case "file_password":
                await ManageFilePasswordAsync(item);
                break;
            case "currency_rates":
                await ManageCurrencyRatesAsync(item);
                break;
            case "home_stats":
                await Shell.Current.GoToAsync("datasettings");
                break;
            case "protect":
            case "permission":
                {
                    var isProtect = item.Key == "protect";
                    var title = isProtect ? "后台保护管理" : "系统权限管理";
                    var desc = isProtect
                        ? "将打开系统设置中的应用详情页，可在其中配置后台运行 / 电池优化白名单（不同机型入口名称略有差异）。"
                        : "将打开系统设置中的应用详情页，可在其中查看并授予应用权限。";
                    var open = await Shell.Current.DisplayAlert(title, desc, "打开系统设置", "取消");
                    if (!open) break;
                    try
                    {
                        Microsoft.Maui.ApplicationModel.AppInfo.Current.ShowSettingsUI();
                    }
                    catch (Exception ex)
                    {
                        await Shell.Current.DisplayAlert("无法打开", $"当前平台不支持直接跳转：{ex.Message}", "好");
                    }
                    break;
                }
            default:
                if (Unavailable.TryGetValue(item.Key, out var reason))
                    await Shell.Current.DisplayAlert(item.Title,
                        $"{reason}。\n\n该项在当前版本暂不可用，设置项予以保留以便后续版本接入对应能力。", "好");
                else
                    await UiFeedback.ToastAsync($"{item.Title}：尚未开放，敬请期待");
                break;
        }
    }

    /// <summary>设置 / 修改 / 清除导出与备份文件的加密密码。</summary>
    private async Task ManageFilePasswordAsync(SettingsItem item)
    {
        var options = _s.FilePasswordSet
            ? new[] { "修改密码", "清除密码" }
            : new[] { "设置密码" };

        var choice = await Shell.Current.DisplayActionSheet(
            "文件加密密码", "取消", null, options);
        if (string.IsNullOrEmpty(choice) || choice == "取消") return;

        if (choice == "清除密码")
        {
            var confirm = await Shell.Current.DisplayAlert("清除密码",
                "清除后新的导出与备份文件不再加密；已加密的旧文件仍需原密码才能解密。", "清除", "取消");
            if (!confirm) return;

            await FileEncryptionService.ClearPasswordAsync();
            _s.FilePasswordSet = false;
            item.ValueText = "未设置";
            AppSettings.BumpUiVersion();
            await UiFeedback.ToastAsync("已清除文件加密密码");
            return;
        }

        var password = await Shell.Current.DisplayPromptAsync("设置文件加密密码",
            "输入 6-32 位密码，之后导出的账单与本地备份都会用它加密。", "确定", "取消",
            "请输入密码", 32);
        if (password == null) return;
        if (password.Length < 6)
        {
            await Shell.Current.DisplayAlert("密码太短", "请至少输入 6 位密码。", "好");
            return;
        }

        var confirmText = await Shell.Current.DisplayPromptAsync("确认密码",
            "请再次输入相同的密码。", "完成", "取消", "请再次输入", 32);
        if (confirmText == null) return;
        if (confirmText != password)
        {
            await Shell.Current.DisplayAlert("密码不一致", "两次输入的密码不同，请重新设置。", "好");
            return;
        }

        await FileEncryptionService.SetPasswordAsync(password);
        _s.FilePasswordSet = true;
        item.ValueText = "已设置";
        AppSettings.BumpUiVersion();
        await UiFeedback.ToastAsync("密码已设置，导出与备份文件将加密保存");
    }

    /// <summary>离线汇率维护：选择币种改汇率 / 启用停用，或新增自定义币种。</summary>
    private async Task ManageCurrencyRatesAsync(SettingsItem item)
    {
        while (true)
        {
            var list = CurrencyService.All.ToList();
            var options = list.Select(c => c.Summary)
                .Concat(new[] { "添加自定义币种", "恢复默认汇率" })
                .ToArray();

            var choice = await Shell.Current.DisplayActionSheet("汇率设置（离线）", "取消", null, options);
            if (string.IsNullOrEmpty(choice) || choice == "取消") break;

            if (choice == "添加自定义币种")
            {
                await AddCurrencyAsync();
                item.ValueText = ValueTextForKey("currency_rates");
                continue;
            }

            if (choice == "恢复默认汇率")
            {
                var confirm = await Shell.Current.DisplayAlert("恢复默认汇率",
                    "将把币种与汇率恢复为内置默认值，自定义币种会被删除。", "恢复", "取消");
                if (!confirm) continue;
                CurrencyService.ResetDefaults();
                item.ValueText = ValueTextForKey("currency_rates");
                await UiFeedback.ToastAsync("已恢复默认汇率");
                continue;
            }

            var picked = list.FirstOrDefault(c => choice.StartsWith(c.Code + " ", StringComparison.OrdinalIgnoreCase));
            if (picked == null) continue;

            var actions = new List<string> { "修改汇率" };
            if (!picked.IsBase)
                actions.Add(picked.Enabled ? "停用（记账页不再显示）" : "启用（记账页可选）");

            var action = await Shell.Current.DisplayActionSheet($"{picked.Code} {picked.Name}", "取消", null, actions.ToArray());
            if (string.IsNullOrEmpty(action) || action == "取消") continue;

            if (action.StartsWith("停用") || action.StartsWith("启用"))
            {
                CurrencyService.SetEnabled(picked.Code, action.StartsWith("启用"));
                item.ValueText = ValueTextForKey("currency_rates");
                await UiFeedback.ToastAsync(action.StartsWith("启用") ? $"已启用 {picked.Code}" : $"已停用 {picked.Code}");
                continue;
            }

            var input = await Shell.Current.DisplayPromptAsync($"{picked.Code} {picked.Name}",
                "输入 1 单位该币种可兑换的人民币金额。", "保存", "取消",
                picked.RateText, 12, Keyboard.Numeric);
            if (input == null) continue;

            if (!decimal.TryParse(input.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) || rate <= 0)
            {
                await Shell.Current.DisplayAlert("汇率无效", "请输入大于 0 的数字，例如 7.25。", "好");
                continue;
            }

            CurrencyService.SaveRate(picked.Code, rate);
            item.ValueText = ValueTextForKey("currency_rates");
            await UiFeedback.ToastAsync($"{picked.Code} 汇率已更新为 {rate:0.####}");
        }
    }

    private async Task AddCurrencyAsync()
    {
        var codeInput = await Shell.Current.DisplayPromptAsync("添加币种",
            "输入币种代码，例如 CAD。", "下一步", "取消", "CAD", 8);
        if (string.IsNullOrWhiteSpace(codeInput)) return;

        var code = codeInput.Trim().ToUpperInvariant();
        if (CurrencyService.All.Any(c => c.Code == code))
        {
            await Shell.Current.DisplayAlert("币种已存在", $"{code} 已在列表中，可直接修改汇率。", "好");
            return;
        }

        var nameInput = await Shell.Current.DisplayPromptAsync("添加币种",
            $"{code} 的中文名称，例如 加拿大元。", "下一步", "取消", "币种名称", 12);
        if (string.IsNullOrWhiteSpace(nameInput)) return;

        var rateInput = await Shell.Current.DisplayPromptAsync("添加币种",
            $"输入 1 {code} 可兑换的人民币金额。", "保存", "取消", "7.25", 12, Keyboard.Numeric);
        if (!decimal.TryParse(rateInput?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) || rate <= 0)
        {
            await Shell.Current.DisplayAlert("汇率无效", "请输入大于 0 的数字，例如 7.25。", "好");
            return;
        }

        CurrencyService.AddOrUpdate(new CurrencyRate
        {
            Code = code,
            Name = nameInput.Trim(),
            Symbol = code,
            RateToCny = rate,
            Enabled = true,
        });
        await UiFeedback.ToastAsync($"已添加币种 {code}");
    }
}
