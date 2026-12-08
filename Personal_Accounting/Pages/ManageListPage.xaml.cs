using Personal_Accounting.Models;
using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class ManageListPage : ContentPage
{
    private readonly ManageListPageModel _model;

    public ManageListPage(ManageListPageModel model)
    {
        InitializeComponent();
        _model = model;
        BindingContext = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _model.LoadAsync();
            UpdateTabStyle();
        }
        catch (Exception ex)
        {
            await DisplayAlert("加载失败", ex.Message, "好");
        }
    }

    private void UpdateTabStyle()
    {
        if (!_model.IsCategoryMode) return;
        bool isExpense = _model.CurrentTab == TxType.Expense;
        TabExpense.BackgroundColor = isExpense
            ? Microsoft.Maui.Graphics.Color.FromArgb("#E55C5C")
            : Microsoft.Maui.Graphics.Colors.Transparent;
        TabExpense.TextColor = isExpense
            ? Microsoft.Maui.Graphics.Colors.White
            : Microsoft.Maui.Graphics.Color.FromArgb("#355148");
        TabIncome.BackgroundColor = !isExpense
            ? Microsoft.Maui.Graphics.Color.FromArgb("#4E9B87")
            : Microsoft.Maui.Graphics.Colors.Transparent;
        TabIncome.TextColor = !isExpense
            ? Microsoft.Maui.Graphics.Colors.White
            : Microsoft.Maui.Graphics.Color.FromArgb("#355148");
    }

    private void OnExpenseTab(object? sender, EventArgs e)
    {
        if (_model.CurrentTab == TxType.Expense) return;
        _model.CurrentTab = TxType.Expense;
        UpdateTabStyle();
    }

    private void OnIncomeTab(object? sender, EventArgs e)
    {
        if (_model.CurrentTab == TxType.Income) return;
        _model.CurrentTab = TxType.Income;
        UpdateTabStyle();
    }

    private async void OnBack(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");

    // ---- 分类行按钮 ----

    private CategoryRow? RowOf(object? sender) =>
        (sender as BindableObject)?.BindingContext as CategoryRow;

    private async void OnAddChildClicked(object? sender, EventArgs e)
    {
        var row = RowOf(sender);
        if (row == null) return;
        await _model.AddChildCommand.ExecuteAsync(row);
    }

    private async void OnEditClicked(object? sender, EventArgs e)
    {
        var row = RowOf(sender);
        if (row == null) return;
        await _model.EditCommand.ExecuteAsync(row);
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        var row = RowOf(sender);
        if (row == null) return;
        await _model.DeleteCommand.ExecuteAsync(row);
    }

    private void OnToggleExpandClicked(object? sender, EventArgs e)
    {
        var row = RowOf(sender);
        if (row == null) return;
        _model.ToggleExpandCommand.Execute(row);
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
            _model.OnlyThisLedger ? "显示全部账本分类" : "仅显示当前账本分类",
            "快捷删除分类",
            "恢复系统分类");
        if (string.IsNullOrEmpty(choice) || choice == "取消") return;
        if (choice.StartsWith("仅显示") || choice.StartsWith("显示全部"))
            _model.OnlyLedgerToggleCommand.Execute(null);
        else if (choice.StartsWith("快捷删除"))
            await _model.QuickDeleteCommand.ExecuteAsync(null);
        else if (choice.StartsWith("恢复"))
            await _model.ResetPresetCommand.ExecuteAsync(null);
        UpdateTabStyle();
    }
}
