using CommunityToolkit.Mvvm.ComponentModel;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>新增 / 编辑一条自定义智能分类</summary>
public partial class SmartKeywordEditPageModel : ObservableObject, IQueryAttributable
{
    private readonly SmartKeywordRepository _keywords;
    private readonly CategoryRepository _categories;
    private readonly LedgerContext _ledger;

    private long _editId;
    private long _categoryId;

    public SmartKeywordEditPageModel(SmartKeywordRepository keywords, CategoryRepository categories, LedgerContext ledger)
    {
        _keywords = keywords;
        _categories = categories;
        _ledger = ledger;
    }

    [ObservableProperty] private string keywords = "";
    [ObservableProperty] private string categoryText = "";
    [ObservableProperty] private string categoryIcon = "";
    [ObservableProperty] private bool hasCategory;

    public string Title => _editId > 0 ? "编辑智能分类" : "新增智能分类";

    /// <summary>可选分类（供弹层使用）</summary>
    public List<Category> Categories { get; private set; } = new();

    public long LedgerId { get; private set; }
    public long CategoryId => _categoryId;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var raw) && long.TryParse(raw?.ToString(), out var id))
            _editId = id;
        OnPropertyChanged(nameof(Title));
    }

    public async Task LoadAsync()
    {
        LedgerId = await _ledger.EnsureValidAsync();
        Categories = await _categories.GetAllAsync();

        if (_editId <= 0) return;

        var item = await _keywords.GetByIdAsync(_editId);
        if (item == null) return;

        Keywords = string.Join(" ", item.SplitKeywords());
        SetCategory(item.CategoryId);
    }

    /// <summary>弹层确定后回填分类</summary>
    public void SetCategory(long categoryId)
    {
        _categoryId = categoryId;

        var category = Categories.FirstOrDefault(c => c.Id == categoryId);
        if (category == null)
        {
            HasCategory = false;
            CategoryText = "";
            CategoryIcon = "";
            return;
        }

        var parent = category.ParentId == 0
            ? null
            : Categories.FirstOrDefault(c => c.Id == category.ParentId);

        HasCategory = true;
        CategoryIcon = string.IsNullOrEmpty(category.Icon) ? "📄" : category.Icon;
        CategoryText = parent == null ? category.Name : $"{parent.Name}-{category.Name}";
    }

    /// <summary>校验并保存，返回是否已保存成功</summary>
    public async Task<bool> SaveAsync()
    {
        var words = (Keywords ?? "")
            .Split(new[] { ' ', '\u3000', ',', '，', '、', ';', '；', '\n' },
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct()
            .ToArray();

        if (words.Length == 0)
        {
            await Shell.Current.DisplayAlert("提示", "请先填写关键词，例如「肯打鸡」。", "好");
            return false;
        }

        if (_categoryId <= 0)
        {
            await Shell.Current.DisplayAlert("提示", "请选择这些关键词对应的类别。", "好");
            return false;
        }

        var text = string.Join(" ", words);

        if (_editId > 0)
        {
            var existing = await _keywords.GetByIdAsync(_editId);
            if (existing == null) return false;
            existing.Keywords = text;
            existing.CategoryId = _categoryId;
            await _keywords.UpdateAsync(existing);
        }
        else
        {
            await _keywords.AddAsync(new SmartKeyword { Keywords = text, CategoryId = _categoryId });
        }

        return true;
    }
}
