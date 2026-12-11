using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;

namespace Personal_Accounting.PageModels;

public partial class CategoryEditPageModel : ObservableObject, IQueryAttributable
{
    private readonly CategoryRepository _categories;
    private readonly LedgerContext _ledger;

    // 路由参数
    private long _editId;
    private long _parentId;
    private TxType _predefinedType = TxType.Expense;

    [ObservableProperty] private string title = "新增分类";
    [ObservableProperty] private string name = "";
    [ObservableProperty] private string icon = "📄";
    [ObservableProperty] private string darkIcon = "";
    [ObservableProperty] private string color = "#67B39F";
    [ObservableProperty] private bool onlyThisLedger;
    [ObservableProperty] private TxType type = TxType.Expense;

    /// <summary>所属一级分类名称，用于顶部面包屑提示</summary>
    [ObservableProperty] private string parentName = "";

    public bool HasParent => !string.IsNullOrEmpty(ParentName);

    partial void OnParentNameChanged(string value) => OnPropertyChanged(nameof(HasParent));

    /// <summary>编辑模式（已存在）还是新增模式</summary>
    public bool IsEditing => _editId > 0;

    public CategoryEditPageModel(CategoryRepository categories, LedgerContext ledger)
    {
        _categories = categories;
        _ledger = ledger;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var idRaw) && long.TryParse(idRaw?.ToString(), out var id))
            _editId = id;
        if (query.TryGetValue("parent", out var pRaw) && long.TryParse(pRaw?.ToString(), out var p))
            _parentId = p;
        if (query.TryGetValue("type", out var tRaw) && int.TryParse(tRaw?.ToString(), out var t))
            _predefinedType = (TxType)t;
    }

    public async Task LoadAsync()
    {
        long ledgerId = 0;
        try { ledgerId = await _ledger.EnsureValidAsync(); } catch { }

        if (_editId > 0)
        {
            // 编辑
            var c = await _categories.GetByIdAsync(_editId);
            if (c == null)
            {
                Title = "分类不存在";
                return;
            }
            Title = "编辑分类";
            Name = c.Name;
            Icon = c.Icon ?? "📄";
            DarkIcon = c.DarkIcon ?? "";
            Color = c.Color ?? "#67B39F";
            Type = c.Type;
            OnlyThisLedger = c.OnlyLedgerId == ledgerId;

            if (c.ParentId > 0)
            {
                var parent = await _categories.GetByIdAsync(c.ParentId);
                ParentName = parent?.Name ?? "";
            }
            return;
        }

        // 新增
        Title = _parentId > 0 ? "新增子分类" : "新增一级分类";
        Type = _predefinedType;
        OnlyThisLedger = false;

        if (_parentId > 0)
        {
            var parent = await _categories.GetByIdAsync(_parentId);
            ParentName = parent?.Name ?? "";
        }
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            await Shell.Current.DisplayAlert("提示", "请输入分类名称", "好");
            return;
        }
        Name = Name.Trim();

        // 同级（同一父分类下）不允许重名，编辑时排除自身
        var allCategories = await _categories.GetAllAsync();
        long sameLevelParent = _parentId;
        if (_editId > 0)
            sameLevelParent = allCategories.FirstOrDefault(c => c.Id == _editId)?.ParentId ?? _parentId;
        if (allCategories.Any(c => c.Id != _editId && c.ParentId == sameLevelParent && c.Name == Name))
        {
            await Shell.Current.DisplayAlert("提示", "同级已存在同名分类，请换一个名称", "好");
            return;
        }

        long ledgerId = 0;
        try { ledgerId = await _ledger.EnsureValidAsync(); } catch { }

        if (_editId > 0)
        {
            var existing = await _categories.GetByIdAsync(_editId);
            if (existing == null) return;
            existing.Name = Name;
            existing.Icon = Icon;
            existing.DarkIcon = DarkIcon;
            existing.Color = Color;
            existing.Type = Type;
            existing.OnlyLedgerId = OnlyThisLedger ? ledgerId : 0;
            await _categories.UpdateAsync(existing);
        }
        else
        {
            long actualParent = _parentId;
            if (actualParent > 0)
            {
                var parent = await _categories.GetByIdAsync(actualParent);
                if (parent != null) Type = parent.Type;
            }
            // SortOrder 取同级兄弟数（同一父分类 + 同一收支类型），而不是该类型全部分类数
            var parentSort = allCategories.Count(c => c.ParentId == actualParent && c.Type == Type);

            await _categories.AddAsync(new Category
            {
                Name = Name,
                ParentId = actualParent,
                Icon = Icon,
                DarkIcon = DarkIcon,
                Color = Color,
                Type = Type,
                SortOrder = parentSort,
                IsPreset = false,
                OnlyLedgerId = OnlyThisLedger ? ledgerId : 0,
            });
        }

        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    public async Task CancelAsync() => await Shell.Current.GoToAsync("..");

    [RelayCommand]
    public void PickIcon(string glyph)
    {
        Icon = glyph;
    }

    [RelayCommand]
    public void PickDarkIcon(string glyph)
    {
        DarkIcon = glyph == DarkIcon ? "" : glyph;
    }
}
