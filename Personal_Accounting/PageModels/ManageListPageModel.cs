using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>分类管理的一行（父或子，扁平列表中的一个单元格）</summary>
public partial class CategoryRow : ObservableObject
{
    public long Id { get; set; }
    public bool IsParent { get; set; }
    public long ParentId { get; set; }

    [ObservableProperty] private string icon = "";
    [ObservableProperty] private string name = "";
    [ObservableProperty] private bool expanded;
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

    private string _mode = "category";
    private long _currentLedgerId;

    /// <summary>父分类 Id → 子行缓存，用于展开时增量插入</summary>
    private readonly Dictionary<long, List<CategoryRow>> _childCache = new();

    public ManageListPageModel(CategoryRepository categories, TagRepository tags,
        LedgerRepository ledgers, LedgerContext ledger)
    {
        _categories = categories;
        _tags = tags;
        _ledgers = ledgers;
        _ledger = ledger;
    }

    [ObservableProperty] private string title = "分类管理";
    [ObservableProperty] private string addText = "新增分类";
    [ObservableProperty] private TxType currentTab = TxType.Expense;
    [ObservableProperty] private bool onlyThisLedger;

    /// <summary>扁平分类列表：父行 + 已展开父行的子行，整表替换只触发一次通知</summary>
    [ObservableProperty] private ObservableCollection<CategoryRow> categoryRows = new();

    /// <summary>非分类模式的简表（账本/标签）</summary>
    public ObservableCollection<ManageRow> SimpleRows { get; } = new();

    public bool IsCategoryMode => _mode == "category";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("mode", out var mode) && mode?.ToString() is { Length: > 0 } value)
            _mode = value;
    }

    public async Task LoadAsync()
    {
        _currentLedgerId = await _ledger.EnsureValidAsync();
        Title = _mode switch
        {
            "tag" => "标签管理",
            "ledger" => "账本管理",
            _ => "分类管理",
        };
        AddText = _mode switch
        {
            "tag" => "新增标签",
            "ledger" => "新增账本",
            _ => "新增分类",
        };

        if (_mode == "category")
            await LoadCategoriesAsync();
        else
            await LoadSimpleRowsAsync();
    }

    private async Task LoadCategoriesAsync()
    {
        var list = OnlyThisLedger
            ? await _categories.GetByLedgerAsync(_currentLedgerId)
            : await _categories.GetAllAsync();

        // 保留已展开的父分类
        var expandedIds = CategoryRows
            .Where(r => r.IsParent && r.Expanded)
            .Select(r => r.Id)
            .ToHashSet();

        _childCache.Clear();

        var parents = list
            .Where(c => c.ParentId == 0 && c.Type == CurrentTab)
            .OrderBy(c => c.SortOrder)
            .ToList();
        var childrenByParent = list
            .Where(c => c.ParentId != 0 && c.Type == CurrentTab)
            .GroupBy(c => c.ParentId)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.SortOrder).ToList());

        var flat = new List<CategoryRow>(parents.Count * 2);
        foreach (var p in parents)
        {
            var kids = new List<CategoryRow>();
            if (childrenByParent.TryGetValue(p.Id, out var raw))
                foreach (var c in raw)
                    kids.Add(new CategoryRow
                    {
                        Id = c.Id,
                        IsParent = false,
                        ParentId = p.Id,
                        Icon = c.Icon,
                        Name = c.Name,
                    });
            _childCache[p.Id] = kids;

            var isExpanded = expandedIds.Contains(p.Id);
            flat.Add(new CategoryRow
            {
                Id = p.Id,
                IsParent = true,
                ParentId = 0,
                Icon = p.Icon,
                Name = p.Name,
                Expanded = isExpanded,
            });
            if (isExpanded) flat.AddRange(kids);
        }

        // 整表替换：只触发一次 PropertyChanged，避免逐项增删引起的重复布局
        CategoryRows = new ObservableCollection<CategoryRow>(flat);
    }

    private async Task LoadSimpleRowsAsync()
    {
        SimpleRows.Clear();
        switch (_mode)
        {
            case "tag":
                foreach (var tag in await _tags.GetAllAsync())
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

    // ---- 分类相关命令 ----

    [RelayCommand]
    public async Task AddParentAsync()
    {
        await Shell.Current.GoToAsync($"categoryedit?id=0&type={(int)CurrentTab}&parent=0");
    }

    [RelayCommand]
    public async Task AddChildAsync(CategoryRow? parent)
    {
        if (parent == null) return;
        await Shell.Current.GoToAsync($"categoryedit?id=0&type={(int)CurrentTab}&parent={parent.Id}");
    }

    [RelayCommand]
    public async Task EditAsync(CategoryRow? row)
    {
        if (row == null) return;
        await Shell.Current.GoToAsync($"categoryedit?id={row.Id}");
    }

    /// <summary>展开/折叠：只对扁平列表做局部增删，避免整行重测</summary>
    [RelayCommand]
    public void ToggleExpand(CategoryRow? row)
    {
        if (row == null || !row.IsParent) return;
        var idx = CategoryRows.IndexOf(row);
        if (idx < 0) return;

        if (row.Expanded)
        {
            row.Expanded = false;
            while (idx + 1 < CategoryRows.Count && !CategoryRows[idx + 1].IsParent)
                CategoryRows.RemoveAt(idx + 1);
        }
        else
        {
            row.Expanded = true;
            if (!_childCache.TryGetValue(row.Id, out var kids)) return;
            var insertAt = idx + 1;
            foreach (var kid in kids)
                CategoryRows.Insert(insertAt++, kid);
        }
    }

    [RelayCommand]
    public async Task DeleteAsync(CategoryRow? row)
    {
        if (row == null) return;
        var usage = await _categories.GetUsageAsync(row.Id);
        if (usage > 0)
        {
            await Shell.Current.DisplayAlert("无法删除", "该分类下还有记账记录，请先修改或删除这些账单。", "好");
            return;
        }
        var confirm = await Shell.Current.DisplayAlert("删除确认", $"确定删除「{row.Name}」吗？", "删除", "取消");
        if (!confirm) return;
        await _categories.DeleteAsync(row.Id);
        await LoadCategoriesAsync();
    }

    [RelayCommand]
    public async Task QuickDeleteAsync()
    {
        var confirm = await Shell.Current.DisplayAlert("快捷删除", "允许删除系统分类吗？\n1. 自动把引用这些分类的账单转移到「其他支出/其他收入」\n2. 删除所有可删除分类\n确定继续？", "继续", "取消");
        if (!confirm) return;

        var all = await _categories.GetAllAsync();
        var otherExpense = all.FirstOrDefault(c => c.IsPreset && c.Type == TxType.Expense && c.Name.Contains("其他"));
        var otherIncome = all.FirstOrDefault(c => c.IsPreset && c.Type == TxType.Income && c.Name.Contains("其他"));

        var toDelete = all.Where(c => c.IsPreset && c.ParentId == 0).ToList();
        int moved = 0;
        foreach (var parent in toDelete)
        {
            var target = parent.Type == TxType.Expense ? otherExpense : otherIncome;
            if (target != null && parent.Id != target.Id)
            {
                moved += await _categories.MoveUsageAsync(parent.Id, target.Id);
                await _categories.DeleteAsync(parent.Id);
            }
        }
        await LoadCategoriesAsync();
        await Shell.Current.DisplayAlert("完成", $"已移动 {moved} 条账单，删除预设分类 {toDelete.Count} 个。", "好");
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
            await _tags.AddAsync(name.Trim());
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

    // 属性变更后统一在 UI 线程重新加载，避免跨线程修改集合
    partial void OnCurrentTabChanged(TxType value) => _ = ReloadCategoriesSafeAsync();
    partial void OnOnlyThisLedgerChanged(bool value) => _ = ReloadCategoriesSafeAsync();

    private async Task ReloadCategoriesSafeAsync()
    {
        try
        {
            await LoadCategoriesAsync();
        }
        catch
        {
            // 忽略刷新异常，保证页面可用
        }
    }
}
