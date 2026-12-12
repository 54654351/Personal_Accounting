using Personal_Accounting.Models;
using Personal_Accounting.PageModels;
using Personal_Accounting.Services;

namespace Personal_Accounting.Pages;

public partial class ManageListPage : ContentPage
{
    private readonly ManageListPageModel _model;

    public ManageListPage(ManageListPageModel model)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        InitializeComponent();
        PerfTrace.Log($"manage ctor InitializeComponent={sw.ElapsedMilliseconds}ms");
        _model = model;
        BindingContext = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        PerfTrace.Log("manage OnAppearing");
        // 分类只有十来组、且数据有版本缓存，直接加载即可；
        // 原来空等 120ms 再填，点击后反而多出一段空白期。
        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            await _model.LoadAsync();
            PerfTrace.Log($"manage LoadAsync={sw.ElapsedMilliseconds}ms");
            UpdateTabStyle();
        }
        catch (Exception ex)
        {
            try { await DisplayAlert("加载失败", ex.Message, "好"); } catch { }
        }
    }

    private bool _layoutLogged;

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (_layoutLogged || width <= 0 || height <= 0) return;
        _layoutLogged = true;
        PerfTrace.Log($"manage first layout {width:F0}x{height:F0} 控件数={this.GetVisualTreeDescendants().Count()}");
    }

    /// <summary>顶部「支出 / 收入」文字切换：选中项更大更粗</summary>
    private void UpdateTabStyle()
    {
        var isExpense = _model.CurrentTab == TxType.Expense;
        Apply(TabExpense, isExpense);
        Apply(TabIncome, !isExpense);

        static void Apply(Label label, bool active)
        {
            var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
            label.FontSize = active ? 20 : 18;
            label.FontAttributes = active ? FontAttributes.Bold : FontAttributes.None;
            label.TextColor = active
                ? Color.FromArgb(dark ? "#ECF2EF" : "#2B2F2D")
                : Color.FromArgb(dark ? "#8CA09A" : "#8C9A94");
        }
    }

    private void OnExpenseTab(object? sender, TappedEventArgs e)
    {
        if (_model.CurrentTab == TxType.Expense) return;
        _model.CurrentTab = TxType.Expense;
        UpdateTabStyle();
    }

    private void OnIncomeTab(object? sender, TappedEventArgs e)
    {
        if (_model.CurrentTab == TxType.Income) return;
        _model.CurrentTab = TxType.Income;
        UpdateTabStyle();
    }

    private async void OnBack(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync("..", animate: false);

    // ---- 分类卡片 ----

    private static CategoryRow? ParentOf(object? sender) =>
        (sender as BindableObject)?.BindingContext as CategoryRow;

    /// <summary>点击头部：展开或折叠二级分类</summary>
    private void OnHeaderTapped(object? sender, TappedEventArgs e)
    {
        if (ParentOf(sender) is not { } row) return;
        _model.ToggleExpandCommand.Execute(row);
    }

    /// <summary>点击二级分类：编辑；点击末尾「新增」：新增二级分类</summary>
    private async void OnChildTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not CategoryChild child) return;

        if (child.IsAdd)
            await _model.AddChildAsync(child.ParentId);
        else
            await _model.EditCategoryAsync(child.Id);
    }

    /// <summary>拖动手柄：排序与更多操作（字体图标 Label 的点击入口）。</summary>
    private async void OnSortTapped(object? sender, TappedEventArgs e)
    {
        if (ParentOf(sender) is not { } row) return;
        await ShowSortMenuAsync(row);
    }

    private async Task ShowSortMenuAsync(CategoryRow row)
    {
        var choice = await DisplayActionSheet(row.Name, "取消", null,
            "上移", "下移", "编辑分类", "新增二级分类", "删除分类");

        switch (choice)
        {
            case "上移":
                await _model.MoveUpAsync(row);
                break;
            case "下移":
                await _model.MoveDownAsync(row);
                break;
            case "编辑分类":
                await _model.EditCategoryAsync(row.Id);
                break;
            case "新增二级分类":
                await _model.AddChildAsync(row.Id);
                break;
            case "删除分类":
                await _model.DeleteCategoryAsync(row.Id, row.Name);
                break;
        }
    }

    private async void OnAddCategoryTapped(object? sender, TappedEventArgs e)
    {
        await _model.AddParentAsync();
    }

    // ---- 账本/标签行 ----

    private void OnSimpleRowTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ManageRow row)
            _ = _model.SelectSimpleCommand.ExecuteAsync(row);
    }

    private void OnSimpleRowDeleteClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ManageRow row)
            _ = _model.DeleteSimpleCommand.ExecuteAsync(row);
    }

    private async void OnMoreMenu(object? sender, EventArgs e)
    {
        if (!_model.IsCategoryMode) return;

        var choice = await DisplayActionSheet("分类管理", "取消", null,
            _model.OnlyThisLedger ? "按账本显示分类：仅当前账本" : "按账本显示分类：全部账本",
            "快捷删除分类",
            "恢复系统分类");

        if (string.IsNullOrEmpty(choice) || choice == "取消") return;

        if (choice.StartsWith("按账本显示"))
            _model.OnlyLedgerToggleCommand.Execute(null);
        else if (choice.StartsWith("快捷删除"))
            await _model.QuickDeleteCommand.ExecuteAsync(null);
        else if (choice.StartsWith("恢复"))
            await _model.ResetPresetCommand.ExecuteAsync(null);

        UpdateTabStyle();
    }
}
