using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>一条自定义智能分类规则的展示模型</summary>
public class KeywordRow
{
    public long Id { get; set; }
    public string KeywordsText { get; set; } = "";
    public string Icon { get; set; } = "📄";
    public string CategoryText { get; set; } = "";
}

public partial class SmartKeywordListPageModel : ObservableObject
{
    private readonly SmartKeywordRepository _keywords;
    private readonly CategoryRepository _categories;
    private readonly LedgerContext _ledger;

    public SmartKeywordListPageModel(SmartKeywordRepository keywords, CategoryRepository categories, LedgerContext ledger)
    {
        _keywords = keywords;
        _categories = categories;
        _ledger = ledger;
    }

    public ObservableCollection<KeywordRow> Rows { get; } = new();

    [ObservableProperty] private bool isEmpty = true;
    [ObservableProperty] private string countText = "";

    public async Task LoadAsync()
    {
        await _ledger.EnsureValidAsync();

        var categories = await _categories.GetAllAsync();
        var byId = categories.ToDictionary(c => c.Id);
        var rules = await _keywords.GetAllAsync();

        Rows.Clear();
        foreach (var rule in rules)
        {
            byId.TryGetValue(rule.CategoryId, out var category);
            Rows.Add(new KeywordRow
            {
                Id = rule.Id,
                KeywordsText = string.Join(" ", rule.SplitKeywords()),
                Icon = string.IsNullOrEmpty(category?.Icon) ? "📄" : category!.Icon,
                CategoryText = Describe(category, byId),
            });
        }

        IsEmpty = Rows.Count == 0;
        CountText = IsEmpty ? "" : $"已添加 {Rows.Count} 条规则";
    }

    /// <summary>分类显示成「食品餐饮-午餐」，一级分类只显示自己</summary>
    private static string Describe(Category? category, Dictionary<long, Category> byId)
    {
        if (category == null) return "分类已删除";
        if (category.ParentId == 0) return category.Name;
        return byId.TryGetValue(category.ParentId, out var parent)
            ? $"{parent.Name}-{category.Name}"
            : category.Name;
    }

    public Task AddAsync() => Shell.Current.GoToAsync("keywordedit");

    public Task EditAsync(KeywordRow row) => Shell.Current.GoToAsync($"keywordedit?id={row.Id}");

    public async Task DeleteAsync(KeywordRow row)
    {
        var confirm = await Shell.Current.DisplayAlert("删除规则",
            $"确定删除关键词「{row.KeywordsText}」吗？", "删除", "取消");
        if (!confirm) return;

        await _keywords.DeleteAsync(row.Id);
        await LoadAsync();
    }
}
