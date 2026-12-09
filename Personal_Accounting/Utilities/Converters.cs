using System.Globalization;
using Personal_Accounting.Services;

namespace Personal_Accounting.Utilities;

public class NotEmptyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        !string.IsNullOrWhiteSpace(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b && !b;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b && !b;
}

/// <summary>
/// 账单列表金额配色，跟随「更多设置 → 金额颜色」：
/// 默认支出红 / 收入绿；切换「绿红」后支出绿 / 收入红。
/// </summary>
public class AmountColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Color.FromArgb(value is true ? DisplayPreferences.ExpenseColor : DisplayPreferences.IncomeColor);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class ZeroToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int i && i > 0;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class IsParentToFontSize : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b && b ? 18.0 : 14.0;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class IsParentToBold : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b && b ? FontAttributes.Bold : FontAttributes.None;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>bool? true = 图标 ChevronUp，false/null = ChevronDown（FontImageSource）</summary>
public class BoolToChevronConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isUp = value is bool b && b;
        return isUp
            ? new FontImageSource
            {
                Glyph = Fonts.FluentUI.chevron_up_24_regular,
                FontFamily = "FluentUI",
                Size = 22,
                Color = Color.FromArgb("#7C8A84"),
            }
            : new FontImageSource
            {
                Glyph = Fonts.FluentUI.chevron_down_24_regular,
                FontFamily = "FluentUI",
                Size = 22,
                Color = Color.FromArgb("#7C8A84"),
            };
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>夜间图标空则显示 🚫 占位</summary>
public class DarkIconOrDefaultConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.IsNullOrWhiteSpace(value as string) ? "🔘" : value!;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
