using System.Globalization;

namespace Personal_Accounting.Models;

public static class Money
{
    /// <summary>分 → 金额文本，如 123456 → 1,234.56</summary>
    public static string Format(long cents) =>
        (cents / 100m).ToString("#,##0.00", CultureInfo.InvariantCulture);

    /// <summary>带符号金额，如 支出 -12.00 / 收入 +12.00</summary>
    public static string FormatSigned(long cents, bool isExpense) =>
        (isExpense ? "-" : "+") + Format(Math.Abs(cents));

    /// <summary>分 → 概数文本，如 27100.00 元 → 2.71万</summary>
    public static string FormatCompact(long cents)
    {
        var yuan = cents / 100m;
        if (Math.Abs(yuan) >= 10000m)
            return (yuan / 10000m).ToString("0.##", CultureInfo.InvariantCulture) + "万";
        return Format(cents);
    }

    /// <summary>元（字符串输入）→ 分</summary>
    public static bool TryParseToCents(string? text, out long cents)
    {
        cents = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Replace(",", "").Trim();
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            return false;
        if (value <= 0) return false;
        cents = (long)Math.Round(value * 100m, MidpointRounding.AwayFromZero);
        return true;
    }

    public static long ParseOrDefault(string? text)
    {
        if (!decimal.TryParse((text ?? "").Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var v))
            return 0;
        return (long)Math.Round(v * 100m, MidpointRounding.AwayFromZero);
    }
}
