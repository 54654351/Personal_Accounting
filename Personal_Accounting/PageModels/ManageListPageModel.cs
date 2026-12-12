using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>一级分类卡片：头部一行 + 展开后的二级图标网格</summary>
public partial class CategoryRow : ObservableObject
{
    public long Id { get; set; }
    public string Icon { get; set; } = "";
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }

    [ObservableProperty] private bool expanded;

    /// <summary>全部二级格子；折叠时不灌进 Children，避免创建上百个用不到的控件</summary>
    private List<CategoryChild> _allChildren = new();

    public ObservableCollection<CategoryChild> Children { get; } = new();

    /// <summary>展开箭头：用字体图标，比文本三角更清晰、大小可控</summary>
    public string Chevron => Expanded
        ? Fonts.FluentUI.chevron_down_20_regular
        : Fonts.FluentUI.chevron_right_20_regular;

    /// <summary>展开区域是否可见</summary>
    public bool ShowChildren => Expanded;

    public void SetChildren(IEnumerable<CategoryChild> children)
    {
        _allChildren = children.ToList();
        SyncChildren();
    }

    partial void OnExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(Chevron));
        OnPropertyChanged(nameof(ShowChildren));
        SyncChildren();
    }

    private void SyncChildren()
    {
        if (!Expanded)
        {
            if (Children.Count > 0) Children.Clear();
            return;
        }
        if (Children.Count == _allChildren.Count) return;
        Children.Clear();
        foreach (var child in _allChildren) Children.Add(child);
    }
}

/// <summary>二级分类格子；IsAdd 表示网格末尾的「新增」入口</summary>
public class CategoryChild
{
    public long Id { get; set; }
    public long ParentId { get; set; }
    public string Icon { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsAdd { get; set; }
    public bool IsNormal => !IsAdd;
}

/// <summary>账本/标签简表的一行</summary>
public class ManageRow
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Badge { get; set; } = "";
    public bool CanDelete { get; set; } = true;
}

public partial class ManageListPageModel : ObservableObject, IQueryAttributable
{
    private readonly CategoryRepository _categories;
    private readonly TagRepository _tags;
    private readonly LedgerRepository _ledgers;
    private readonly LedgerContext _ledger;
    private readonly AppSettings _settings;

    private string _mode = "category";
    private long _currentLedgerId;

    // 分类数据没变化时跳过重建（切 tab、弹窗返回等场景）
    private int _loadedVersion = int.MinValue;
    private int _loadedUiVersion = int.MinValue;
    private string _loadedMode = "";
    private TxType _loadedTab = (TxType)(-1);
    private bool _loadedOnlyLedger;
    private long _loadedLedgerId = -1;

    /// <summary>「仅显示当前账本分类」开关的持久化键</summary>
    private const string OnlyLedgerPrefKey = "manage_only_ledger";

    public ManageListPageModel(CategoryRepository categories, TagRepository tags,
        LedgerRepository ledgers, LedgerContext ledger, AppSettings settings)
    {
        _categories = categories;
        _tags = tags;
        _ledgers = ledgers;
        _ledger = ledger;
        _settings = settings;

        // 直接写 backing field，避免初始化时触发 OnOnlyThisLedgerChanged 造成多余加载
        onlyThisLedger = Preferences.Default.Get(OnlyLedgerPrefKey, false);
    }

    [ObservableProperty] private string title = "分类管理";
    [ObservableProperty] private string addText = "新增分类";
    [ObservableProperty] private TxType currentTab = TxType.Expense;
    [ObservableProperty] private bool onlyThisLedger;

    /// <summary>提示条是否显示（关闭后记住）</summary>
    [ObservableProperty] private bool showTip = !Preferences.Default.Get("category_tip_hidden", false);

    /// <summary>一级分类集合；整表替换只触发一次通知</summary>
    [ObservableProperty] private ObservableCollection<CategoryRow> categoryRows = new();

    /// <summary>非分类模式的简表（账本/标签）</summary>
    public ObservableCollection<ManageRow> SimpleRows { get; } = new();

    public bool IsCategoryMode => _mode == "category";

    /// <summary>账本没有收支类型，顶部「支出/收入」只在分类、标签模式显示</summary>
    public bool ShowTypeTabs => _mode != "ledger";

    private void ApplyAddText() => AddText = _mode switch
    {
        "tag" => CurrentTab == TxType.Income ? "新增收入标签" : "新增支出标签",
        "ledger" => "新增账本",
        _ => "新增分类",
    };

    /// <summary>提示条仅在分类模式且未被关闭时显示</summary>
    public bool ShowCategoryTip => ShowTip && IsCategoryMode;

    partial void OnShowTipChanged(bool value) => OnPropertyChanged(nameof(ShowCategoryTip));

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("mode", out var mode) && mode?.ToString() is { Length: > 0 } value)
            _mode = value;

        OnPropertyChanged(nameof(IsCategoryMode));
        OnPropertyChanged(nameof(ShowCategoryTip));
        OnPropertyChanged(nameof(ShowTypeTabs));
    }

    public async Task LoadAsync()
    {
        // 账本 id 直接读 Preferences（内存）；只有首次或账本切换后才查账本表校验有效性。
        var configuredLedgerId = _settings.CurrentLedgerId;
        if (_currentLedgerId <= 0 || _currentLedgerId != configuredLedgerId)
            _currentLedgerId = await _ledger.EnsureValidAsync();
        Title = _mode switch
        {
            "tag" => "标签管理",
            "ledger" => "账本管理",
            _ => "分类管理",
        };
        ApplyAddText();

        if (_mode == "category")
        {
            var version = CategoryRepository.DataVersion;
            var unchanged = version == _loadedVersion && _loadedMode == _mode
                && _loadedTab == CurrentTab && _loadedOnlyLedger == OnlyThisLedger
                && _loadedLedgerId == _currentLedgerId
                && _loadedUiVersion == AppSettings.UiVersion && CategoryRows.Count > 0;
            if (!unchanged) await LoadCategoriesAsync();
        }
        else
        {
            await LoadSimpleRowsAsync();
        }
    }

    private async Task LoadCategoriesAsync()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var list = OnlyThisLedger
            ? await _categories.GetByLedgerAsync(_currentLedgerId)
            : await _categories.GetAllAsync();
        var dbMs = sw.ElapsedMilliseconds;

        // 保留已展开状态
        var expandedIds = CategoryRows
            .Where(r => r.Expanded)
            .Select(r => r.Id)
            .ToHashSet();

        // 「更多设置 → 时间排序」：desc = 自定义拖拽顺序（SortOrder），asc = 按创建时间（Id）升序
        var byTime = _settings.CategorySort == "asc";
        var parents = list
            .Where(c => c.ParentId == 0 && c.Type == CurrentTab)
            .OrderBy(c => byTime ? c.Id : c.SortOrder)
            .ThenBy(c => c.Id)
            .ToList();

        var childrenByParent = list
            .Where(c => c.ParentId != 0 && c.Type == CurrentTab)
            .GroupBy(c => c.ParentId)
            .ToDictionary(g => g.Key,
                g => g.OrderBy(c => byTime ? c.Id : c.SortOrder).ThenBy(c => c.Id).ToList());

        var rows = new List<CategoryRow>(parents.Count);
        foreach (var p in parents)
        {
            var row = new CategoryRow
            {
                Id = p.Id,
                Icon = p.Icon,
                Name = p.Name,
                SortOrder = p.SortOrder,
                Expanded = expandedIds.Contains(p.Id),
            };

            var children = new List<CategoryChild>();
            if (childrenByParent.TryGetValue(p.Id, out var kids))
                foreach (var c in kids)
                    children.Add(new CategoryChild
                    {
                        Id = c.Id,
                        ParentId = p.Id,
                        Icon = c.Icon,
                        Name = c.Name,
                    });

            // 网格末尾的「新增」格子
            children.Add(new CategoryChild { Id = 0, ParentId = p.Id, Name = "新增", IsAdd = true });
            row.SetChildren(children);

            rows.Add(row);
        }

        CategoryRows = new ObservableCollection<CategoryRow>(rows);
        PerfTrace.Log($"分类构建 db={dbMs}ms total={sw.ElapsedMilliseconds}ms parents={rows.Count} all={list.Count}");

        _loadedVersion = CategoryRepository.DataVersion;
        _loadedUiVersion = AppSettings.UiVersion;
        _loadedMode = _mode;
        _loadedTab = CurrentTab;
        _loadedOnlyLedger = OnlyThisLedger;
        _loadedLedgerId = _currentLedgerId;
    }

    private async Task LoadSimpleRowsAsync()
    {
        SimpleRows.Clear();
        switch (_mode)
        {
            case "tag":
                foreach (var tag in await _tags.GetByTypeAsync(CurrentTab))
                    SimpleRows.Add(new ManageRow { Id = tag.Id, Title = tag.Name, Subtitle = "点击右侧删除" });
                break;
            case "ledger":
                foreach (var item in await _ledgers.GetAllAsync())
                    SimpleRows.Add(new ManageRow
                    {
                        Id = item.Id,
                        Title = item.Name,
                        Subtitle = item.Id == _currentLedgerId ? "当前使用中" : "点击切换",
                        Badge = item.IsDefault ? "默认" : "",
                        CanDelete = item.Id != _currentLedgerId,
                    });
                break;
        }
    }

    // ---- 分类相关 ----

    [RelayCommand]
    public async Task AddParentAsync()
    {
        await Shell.Current.GoToAsync($"categoryedit?id=0&type={(int)CurrentTab}&parent=0");
    }

    public async Task AddChildAsync(long parentId)
    {
        await Shell.Current.GoToAsync($"categoryedit?id=0&type={(int)CurrentTab}&parent={parentId}");
    }

    public async Task EditCategoryAsync(long id)
    {
        if (id <= 0) return;
        await Shell.Current.GoToAsync($"categoryedit?id={id}");
    }

    public async Task DeleteCategoryAsync(long id, string name)
    {
        if (id <= 0) return;

        var recurring = await _categories.GetRecurringUsageAsync(id);
        var tip = recurring > 0
            ? $"\n\n注意：有 {recurring} 条周期记账规则引用了该分类，删除后这些规则将被停用。"
            : "";
        var confirm = await Shell.Current.DisplayAlert("删除确认", $"确定删除「{name}」吗？{tip}", "删除", "取消");
        if (!confirm) return;

        // 仓储层会再做一次引用校验，防止并发或被其他入口绕过
        if (!await _categories.DeleteAsync(id))
        {
            await Shell.Current.DisplayAlert("无法删除", "该分类下还有记账记录，请先修改或删除这些账单。", "好");
            return;
        }
        await LoadCategoriesAsync();
    }

    /// <summary>展开/折叠：网格内嵌在卡片里，只需切换可见性</summary>
    [RelayCommand]
    public void ToggleExpand(CategoryRow? row)
    {
        if (row == null) return;
        row.Expanded = !row.Expanded;
    }

    [RelayCommand]
    public Task MoveUpAsync(CategoryRow? row) => MoveAsync(row, -1);

    [RelayCommand]
    public Task MoveDownAsync(CategoryRow? row) => MoveAsync(row, 1);

    private async Task MoveAsync(CategoryRow? row, int delta)
    {
        if (row == null) return;

        // 按创建时间排序时拖拽看不到效果，用户主动调整顺序就自动切回「自定义排序」
        if (_settings.CategorySort == "asc")
        {
            _settings.CategorySort = "desc";
            AppSettings.BumpUiVersion();
        }

        var list = CategoryRows.ToList();
        var index = list.IndexOf(row);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= list.Count) return;

        var other = list[target];
        (row.SortOrder, other.SortOrder) = (other.SortOrder, row.SortOrder);

        await _categories.UpdateSortOrderAsync(new[]
        {
            new Category { Id = row.Id, SortOrder = row.SortOrder },
            new Category { Id = other.Id, SortOrder = other.SortOrder },
        });

        await LoadCategoriesAsync();
    }

    [RelayCommand]
    public async Task QuickDeleteAsync()
    {
        var confirm = await Shell.Current.DisplayAlert("快捷删除分类", "允许删除系统分类吗？\n1. 自动把引用这些分类的账单转移到「其他支出/其他收入」\n2. 删除所有可删除分类\n确定继续？", "继续", "取消");
        if (!confirm) return;

        var all = await _categories.GetAllAsync();
        // 兜底分类按 IsFallback 标记识别，用户改名也不会失效
        var fallbackExpense = all.FirstOrDefault(c => c.IsFallback && c.Type == TxType.Expense);
        var fallbackIncome = all.FirstOrDefault(c => c.IsFallback && c.Type == TxType.Income);
        if (fallbackExpense == null || fallbackIncome == null)
        {
            await Shell.Current.DisplayAlert("无法继续",
                "未找到兜底分类（其他支出 / 其他收入），请先点「恢复系统分类」补回后再试。", "好");
            return;
        }

        var toDelete = all.Where(c => c.IsPreset && c.ParentId == 0).ToList();
        int moved = 0, deleted = 0;
        foreach (var parent in toDelete)
        {
            var target = parent.Type == TxType.Expense ? fallbackExpense : fallbackIncome;
            if (parent.Id == target.Id) continue;
            moved += await _categories.MoveUsageAsync(parent.Id, target.Id);
            if (await _categories.DeleteAsync(parent.Id)) deleted++;
        }
        await LoadCategoriesAsync();
        await Shell.Current.DisplayAlert("完成", $"已移动 {moved} 条账单，删除预设分类 {deleted} 个。", "好");
    }

    [RelayCommand]
    public async Task ResetPresetAsync()
    {
        var ok = await Shell.Current.DisplayAlert("恢复系统分类", "将删除所有自定义分类，并恢复应用初始的预设分类。确定？", "恢复", "取消");
        if (!ok) return;
        try
        {
            await _categories.ResetPresetAsync();
            await LoadCategoriesAsync();
            await Shell.Current.DisplayAlert("完成", "系统预设分类已恢复。", "好");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("失败", ex.Message, "好");
        }
    }

    [RelayCommand]
    public void OnlyLedgerToggle()
    {
        // 由 OnOnlyThisLedgerChanged 统一触发一次重新加载
        OnlyThisLedger = !OnlyThisLedger;
    }

    [RelayCommand]
    private void DismissTip()
    {
        ShowTip = false;
        Preferences.Default.Set("category_tip_hidden", true);
    }

    [RelayCommand]
    private async Task ShareAsync()
    {
        await Shell.Current.DisplayAlert("分享分类", "分类方案分享与导入尚未开放，后续版本会支持导出分类模板。", "好");
    }

    // ---- 通用分支（账本 / 标签） ----

    [RelayCommand]
    public async Task AddAsync()
    {
        if (_mode == "ledger")
        {
            var name = await Shell.Current.DisplayPromptAsync("新增账本", "请输入账本名称", "创建", "取消", "如：旅行账本");
            if (string.IsNullOrWhiteSpace(name)) return;
            await _ledgers.AddAsync(name.Trim());
            await LoadSimpleRowsAsync();
            return;
        }

        if (_mode == "tag")
        {
            var name = await Shell.Current.DisplayPromptAsync("新增标签", "请输入标签名称", "创建", "取消", "如：出差");
            if (string.IsNullOrWhiteSpace(name)) return;
            await _tags.AddAsync(name.Trim(), CurrentTab);
            await LoadSimpleRowsAsync();
            return;
        }

        await AddParentAsync();
    }

    [RelayCommand]
    public async Task SelectSimpleAsync(ManageRow? row)
    {
        if (row == null) return;
        if (_mode != "ledger" || row.Id == _currentLedgerId) return;
        await _ledger.SwitchAsync(row.Id);
        await LoadAsync();
        await Shell.Current.DisplayAlert("已切换", $"当前账本：{row.Title}", "好");
    }

    [RelayCommand]
    public async Task DeleteSimpleAsync(ManageRow? row)
    {
        if (row == null) return;
        if (!row.CanDelete)
        {
            await Shell.Current.DisplayAlert("无法删除", "当前使用中的账本不能删除，请先切换到其他账本。", "好");
            return;
        }

        var confirm = await Shell.Current.DisplayAlert("删除确认", $"确定删除「{row.Title}」吗？", "删除", "取消");
        if (!confirm) return;

        switch (_mode)
        {
            case "tag":
                await _tags.DeleteAsync(row.Id);
                break;
            case "ledger":
                await _ledgers.DeleteAsync(row.Id);
                break;
        }
        await LoadSimpleRowsAsync();
    }

    // 属性变更后按当前模式重新加载，避免跨线程修改集合
    partial void OnCurrentTabChanged(TxType value) => _ = ReloadSafeAsync();

    partial void OnOnlyThisLedgerChanged(bool value)
    {
        Preferences.Default.Set(OnlyLedgerPrefKey, value);
        _ = ReloadSafeAsync();
    }

    private async Task ReloadSafeAsync()
    {
        try
        {
            if (_mode == "category")
                await LoadCategoriesAsync();
            else
                await LoadSimpleRowsAsync();
            ApplyAddText();
        }
        catch
        {
            // 忽略刷新异常，保证页面可用
        }
    }
}
