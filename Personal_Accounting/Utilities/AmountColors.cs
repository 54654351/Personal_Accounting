namespace Personal_Accounting.Utilities;

/// <summary>
/// 金额颜色：默认「红绿」= 支出红、收入绿；「绿红」= 支出绿、收入红。
/// </summary>
public static class AmountColors
{
    public const string DefaultExpense = "#E55C5C";
    public const string DefaultIncome = "#4E9B87";

    public static string Expense(string? mode) => mode == "red_green" ? DefaultIncome : DefaultExpense;

    public static string Income(string? mode) => mode == "red_green" ? DefaultExpense : DefaultIncome;
}
