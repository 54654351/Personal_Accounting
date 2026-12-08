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
    [ObservableProperty] private string avatarText = "爱";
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
        if (Nickname != nickname)
        {
            Nickname = nickname;
            AvatarText = string.IsNullOrEmpty(nickname) ? "爱" : nickname[..1];
        }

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

        _themeRow = new ProfileRow { Icon = "🎨", Title = "主题外观", Subtitle = ThemeText, Route = "theme" };
        OtherRows.Add(_themeRow);
        OtherRows.Add(new ProfileRow { Icon = "📊", Title = "桌面小部件", Route = "placeholder", Param = "桌面小部件" });
        OtherRows.Add(new ProfileRow { Icon = "📖", Title = "使用手册", Route = "placeholder", Param = "使用手册" });
        OtherRows.Add(new ProfileRow { Icon = "💌", Title = "邀请好友", Route = "placeholder", Param = "邀请好友" });
        OtherRows.Add(new ProfileRow { Icon = "💬", Title = "建议与反馈", Route = "placeholder", Param = "建议与反馈" });
        OtherRows.Add(new ProfileRow { Icon = "⭐", Title = "给应用评分", Route = "placeholder", Param = "给应用评分" });
        OtherRows.Add(new ProfileRow { Icon = "ℹ️", Title = "关于我们", Route = "about" });
        OtherRows.Add(new ProfileRow
        {
            Icon = "📄", Title = "导出诊断日志",
            Subtitle = "用于反馈崩溃问题",
            Route = "diagnostics",
        });
    }

    private static async Task ExportDiagnosticsAsync()
    {
        var log = AppDiagnostics.ReadLog();
        if (string.IsNullOrWhiteSpace(log))
        {
            await Shell.Current.DisplayAlert("诊断日志", "暂无日志内容。", "好");
            return;
        }

        var path = Path.Combine(FileSystem.CacheDirectory, $"diagnostics_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
        File.WriteAllText(path, log);
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "诊断日志",
            File = new ShareFile(path),
        });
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
        var choice = await Shell.Current.DisplayActionSheet("主题外观", "取消", null, "跟随系统", "浅色", "深色");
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
                await Shell.Current.GoToAsync($"manage?mode={param}");
                break;
            case "keywords":
                await Shell.Current.GoToAsync("keywords");
                break;
            case "recurring":
                await Shell.Current.GoToAsync("recurring");
                break;
            case "settings":
                await Shell.Current.GoToAsync("settings");
                break;
            case "backup":
                await Shell.Current.GoToAsync("backup");
                break;
            case "diagnostics":
                await ExportDiagnosticsAsync();
                break;
            case "placeholder" when !string.IsNullOrEmpty(param):
                await Shell.Current.GoToAsync($"placeholder?title={Uri.EscapeDataString(param)}&desc={Uri.EscapeDataString("这个功能会在后续版本上线，敬请期待。")}");
                break;
        }
    }
}
