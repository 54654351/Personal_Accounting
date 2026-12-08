using Personal_Accounting.PageModels;

namespace Personal_Accounting.Utilities;

/// <summary>分类列表：父分类行与子分类行使用不同模板</summary>
public class CategoryRowTemplateSelector : DataTemplateSelector
{
    public DataTemplate? ParentTemplate { get; set; }
    public DataTemplate? ChildTemplate { get; set; }

    protected override DataTemplate? OnSelectTemplate(object item, BindableObject container) =>
        item is CategoryRow { IsParent: false } ? ChildTemplate : ParentTemplate;
}
