using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class BudgetPageModel : ObservableObject
{
    private readonly LedgerContext _ledger;
    private readonly BudgetRepository _budgets;

    private int _year;
    private int _month;

    public BudgetPageModel(LedgerContext ledger, BudgetRepository budgets)
    {
        _ledger = ledger;
        _budgets = budgets;
        var today = DateTime.Today;
        _year = today.Year;
        _month = today.Month;
        MonthTitle = $"{_year}年{_month}月";
    }

    [ObservableProperty] private string monthTitle = "";
    [ObservableProperty] private string amountText = "0";

    public async Task LoadAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        var budget = await _budgets.GetAsync(ledgerId, _year, _month);
        AmountText = (budget / 100m).ToString("0.##");
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        var cents = Money.ParseOrDefault(AmountText);
        await _budgets.SetAsync(ledgerId, _year, _month, cents);
        await Shell.Current.DisplayAlert("已保存", $"{MonthTitle} 预算：{Money.Format(cents)} 元", "好");
        await Shell.Current.GoToAsync("..");
    }
}
