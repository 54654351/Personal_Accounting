using CommunityToolkit.Mvvm.ComponentModel;

namespace Personal_Accounting.Models;

public partial class CalendarDay : ObservableObject
{
    public DateTime Date { get; set; }
    public string DayText { get; set; } = "";
    public string SubText { get; set; } = "";
    public string ExpenseText { get; set; } = "";
    public string IncomeText { get; set; } = "";
    public bool HasExpense { get; set; }
    public bool HasIncome { get; set; }
    public bool InMonth { get; set; } = true;
    public bool IsToday { get; set; }

    [ObservableProperty] private bool isSelected;

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(BackgroundColor));
        OnPropertyChanged(nameof(DayColor));
        OnPropertyChanged(nameof(SubColor));
        OnPropertyChanged(nameof(ExpenseColor));
        OnPropertyChanged(nameof(IncomeColor));
    }

    public Color BackgroundColor => IsSelected ? Color.FromArgb("#67B39F") : Colors.Transparent;
    public Color DayColor => IsSelected ? Colors.White : (InMonth ? Color.FromArgb("#2B2F2D") : Color.FromArgb("#C3C8C5"));
    public Color SubColor => IsSelected ? Color.FromArgb("#DDF0E9") : Color.FromArgb("#9AA5A1");
    public Color ExpenseColor => IsSelected ? Color.FromArgb("#FFF2F2") : Color.FromArgb("#E55C5C");
    public Color IncomeColor => IsSelected ? Color.FromArgb("#E8F7F1") : Color.FromArgb("#4E9B87");
}
