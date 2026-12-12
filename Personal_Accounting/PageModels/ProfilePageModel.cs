using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Personal_Accounting.Data;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public class ProfileEntry
{
    public string Icon { get; set; } = "";
    public string Title { get; set; } = "";
    public string Route { get; set; } = "";
    public string Param { get; set; } = "";
    /// <summary>未上线入口（无路由）用小灰字显示且不可点击</summary>
    public bool IsOperable => !string.IsNullOrEmpty(Route);
}

public partial class ProfileRow : ObservableObject
{
    public string Icon { get; set; } = "";
    public string Title { get; set; } = "";
    public string Route { get; set; } = "";
    public string Param { get; set; } = "";

    /// <summary>副标题是可变项（如主题名），做成可观察属性即可原地刷新，不必重建整行</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSubtitle))]
    private string subtitle = "";

    public bool ShowSubtitle => !string.IsNullOrEmpty(Subtitle);

    /// <summary>placeholder 表示功能未上线：小灰字显示、不可点击</summary>
    public bool IsOperable => Route is not ("" or "placeholder");
}

public partial class ProfilePageModel : ObservableObject
{
    private readonly AppSettings _settings;
    private readonly LedgerContext _ledger;
    private readonly TransactionRepository _transactions;

    // 页面上的四块数据都只建一次，之后只改需要变的文字
    private ProfileRow? _themeRow;
    private bool _rowsBuilt;

    // 账本/账单没变时跳过统计查询
    private long _loadedLedgerId;
    private int _loadedVersion = int.MinValue;

    public ProfilePageModel(AppSettings settings, LedgerContext ledger, TransactionRepository transactions)
    {
        _settings = settings;
        _ledger = ledger;
        _transactions = transactions;
    }

    [ObservableProperty] private string nickname = "我爱记账";
    [ObservableProperty] private string avatarText = "鹏";
    [ObservableProperty] private string daysText = "坚持记账的第 1 天";
    [ObservableProperty] private string countText = "已记录 0 条账单";
    [ObservableProperty] private string themeText = "跟随系统";
    [ObservableProperty] private string ledgerName = "日常账本";

    public ObservableCollection<ProfileEntry> Tiles { get; } = new();
    public ObservableCollection<ProfileRow> DataRows { get; } = new();
    public ObservableCollection<ProfileRow> OtherRows { get; } = new();

    public async Task LoadAsync()
    {
        EnsureRows();

        var ledgerId = await _ledger.EnsureValidAsync();

        var nickname = _settings.Nickname;
        // 头像文字固定为「鹏」，昵称仍可单独修改
        if (Nickname != nickname)
            Nickname = nickname;

        var theme = _settings.ThemeDisplay;
        if (ThemeText != theme)
        {
            ThemeText = theme;
            if (_themeRow != null) _themeRow.Subtitle = theme;
        }

        // 账单条数/第一天：只有换账本或账单有变化才查一次
        var version = TransactionRepository.DataVersion;
        if (version == _loadedVersion && ledgerId == _loadedLedgerId) return;

        if (ledgerId != _loadedLedgerId)
        {
            var ledger = await _ledger.GetCurrentAsync();
            LedgerName = ledger?.Name ?? "日常账本";
        }

        var (count, first) = await _transactions.GetSummaryAsync(ledgerId);
        var days = first == null ? 1 : Math.Max(1, (DateTime.Today - first.Value.Date).Days + 1);

        CountText = $"已记录 {count} 条账单";
        DaysText = $"坚持记账的第 {days} 天";

        _loadedLedgerId = ledgerId;
        _loadedVersion = version;
    }

    /// <summary>九宫格与两段列表都是固定内容，只构建一次</summary>
    private void EnsureRows()
    {
        if (_rowsBuilt) return;
        _rowsBuilt = true;

        Tiles.Add(new ProfileEntry { Icon = "🤖", Title = "自动记账" });
        Tiles.Add(new ProfileEntry { Icon = "🔁", Title = "周期记账", Route = "recurring" });
        Tiles.Add(new ProfileEntry { Icon = "🌟", Title = "愿望清单" });
        Tiles.Add(new ProfileEntry { Icon = "🔤", Title = "分类关键词", Route = "keywords" });
        Tiles.Add(new ProfileEntry { Icon = "📚", Title = "账本管理", Route = "manage", Param = "ledger" });
        Tiles.Add(new ProfileEntry { Icon = "🏷️", Title = "标签管理", Route = "manage", Param = "tag" });
        Tiles.Add(new ProfileEntry { Icon = "🗂️", Title = "分类管理", Route = "manage", Param = "category" });
        Tiles.Add(new ProfileEntry { Icon = "⚙️", Title = "更多设置", Route = "settings" });

        DataRows.Add(new ProfileRow
        {
            Icon = "☁️", Title = "云同步",
            Subtitle = "尚未开放，数据仅存本地",
            Route = "placeholder", Param = "云同步",
        });
        DataRows.Add(new ProfileRow { Icon = "💾", Title = "数据备份", Route = "backup" });
        DataRows.Add(new ProfileRow { Icon = "📤", Title = "导入导出", Route = "importexport" });
        DataRows.Add(new ProfileRow { Icon = "📅", Title = "月度预算", Route = "budget" });

        _themeRow = new ProfileRow { Icon = "🎨", Title = "主题", Subtitle = ThemeText, Route = "theme" };
        OtherRows.Add(_themeRow);
        OtherRows.Add(new ProfileRow { Icon = "🖌️", Title = "外观", Route = "appearance" });
        OtherRows.Add(new ProfileRow { Icon = "📊", Title = "桌面小部件", Route = "placeholder", Param = "桌面小部件" });
        OtherRows.Add(new ProfileRow { Icon = "📖", Title = "使用手册", Route = "placeholder", Param = "使用手册" });
        OtherRows.Add(new ProfileRow { Icon = "ℹ️", Title = "关于我们", Route = "about" });
    }

    public async Task ChangeNicknameAsync()
    {
        var name = await Shell.Current.DisplayPromptAsync("修改昵称", "请输入昵称", "保存", "取消", "我爱记账", 12, Keyboard.Text, Nickname);
        if (string.IsNullOrWhiteSpace(name)) return;
        _settings.Nickname = name.Trim();
        await LoadAsync();
    }

    public async Task PickThemeAsync()
    {
        var choice = await Shell.Current.DisplayActionSheet(
            $"主题（当前：{_settings.ThemeDisplay}）", "取消", null, "跟随系统", "浅色", "深色", "定时切换");
        switch (choice)
        {
            case "浅色":
                _settings.SetTheme("light");
                break;
            case "深色":
                _settings.SetTheme("dark");
                break;
            case "跟随系统":
                _settings.SetTheme("system");
                break;
            case "定时切换":
                var start = await Shell.Current.DisplayPromptAsync("浅色时段开始",
                    "几点开始使用浅色主题（格式 HH:mm，例如 08:00）", "下一步", "取消",
                    initialValue: _settings.ThemeLightStart);
                if (start == null) return;
                var end = await Shell.Current.DisplayPromptAsync("浅色时段结束",
                    "几点切换为深色主题（格式 HH:mm，例如 21:00）", "保存", "取消",
                    initialValue: _settings.ThemeLightEnd);
                if (end == null) return;
                if (!TimeSpan.TryParse(start.Trim(), out var s) || !TimeSpan.TryParse(end.Trim(), out var e))
                {
                    await Shell.Current.DisplayAlert("时间格式有误", "请按 HH:mm 填写，例如 08:00。", "好");
                    return;
                }
                _settings.ThemeLightStart = s.ToString(@"hh\:mm");
                _settings.ThemeLightEnd = e.ToString(@"hh\:mm");
                _settings.SetTheme("auto");
                break;
            default:
                return;
        }

        await LoadAsync();
    }

    public async Task OpenAsync(string route, string param)
    {
        switch (route)
        {
            case "theme":
                await PickThemeAsync();
                break;
            case "budget":
                await Shell.Current.GoToAsync("budget");
                break;
            case "about":
                await Shell.Current.GoToAsync("about");
                break;
            case "importexport":
                await Shell.Current.GoToAsync("importexport");
                break;
            case "manage":
                // 重列表页关闭转场动画：避免滑动动画与首帧控件创建/布局同时占用 UI 线程。
                await Shell.Current.GoToAsync($"manage?mode={param}", animate: false);
                break;
            case "keywords":
                await Shell.Current.GoToAsync("keywords");
                break;
            case "recurring":
                await Shell.Current.GoToAsync("recurring");
                break;
            case "settings":
                await Shell.Current.GoToAsync("settings", animate: false);
                break;
            case "backup":
                await Shell.Current.GoToAsync("backup", animate: false);
                break;
            case "appearance":
                await Shell.Current.GoToAsync("appearance", animate: false);
                break;
        }
    }
}
