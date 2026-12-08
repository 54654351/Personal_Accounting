using System.Text;

namespace Personal_Accounting.Utilities;

/// <summary>中文数字解析（用于语音记账：如「午餐二十五元」）</summary>
public static class ChineseNumber
{
    private static readonly Dictionary<char, int> Digits = new()
    {
        ['零'] = 0, ['〇'] = 0, ['一'] = 1, ['二'] = 2, ['两'] = 2, ['三'] = 3, ['四'] = 4,
        ['五'] = 5, ['六'] = 6, ['七'] = 7, ['八'] = 8, ['九'] = 9,
    };

    private const string Allowed = "零〇一二两三四五六七八九十百千万点块元毛角";

    /// <summary>从一段文本中找出第一个中文金额，返回分</summary>
    public static bool TryFind(string? text, out long cents)
    {
        cents = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var buffer = new StringBuilder();
        foreach (var ch in text + " ")
        {
            if (Allowed.Contains(ch))
            {
                buffer.Append(ch);
                continue;
            }

            if (buffer.Length > 0)
            {
                if (TryParseRun(buffer.ToString(), out cents)) return true;
                buffer.Clear();
            }
        }

        return false;
    }

    private static bool TryParseRun(string run, out long cents)
    {
        cents = 0;
        if (run.Length == 0) return false;

        string integerPart;
        string decimalPart;

        if (run.IndexOfAny(new[] { '块', '元' }) is var unitIndex and >= 0)
        {
            // 「十块五」「一块五毛」这类口语：元单位前是整数，后面是角/分。
            integerPart = run[..unitIndex];
            decimalPart = run[(unitIndex + 1)..];
        }
        else if (run.IndexOf('点') is var pointIndex and >= 0)
        {
            integerPart = run[..pointIndex];
            decimalPart = run[(pointIndex + 1)..];
        }
        else if (run.IndexOfAny(new[] { '毛', '角' }) >= 0)
        {
            // 「五毛」只有小数部分。
            integerPart = "";
            decimalPart = run;
        }
        else
        {
            integerPart = run;
            decimalPart = "";
        }

        decimal value = 0;
        long section = 0;
        int number = 0;
        var hasAny = false;

        foreach (var ch in integerPart)
        {
            if (Digital(ch, out var digit))
            {
                number = digit;
                hasAny = true;
            }
            else if (ch == '十')
            {
                section += (number == 0 ? 1 : number) * 10;
                number = 0;
                hasAny = true;
            }
            else if (ch == '百')
            {
                section += (number == 0 ? 1 : number) * 100;
                number = 0;
                hasAny = true;
            }
            else if (ch == '千')
            {
                section += (number == 0 ? 1 : number) * 1000;
                number = 0;
                hasAny = true;
            }
            else if (ch == '万')
            {
                value += (section + number) * 10000;
                section = 0;
                number = 0;
                hasAny = true;
            }
        }

        value += section + number;

        var fractionDigits = new StringBuilder();
        foreach (var ch in decimalPart)
        {
            if (Digital(ch, out var digit)) fractionDigits.Append(digit);
            if (fractionDigits.Length == 2) break;
        }
        if (fractionDigits.Length == 1)
            value += (fractionDigits[0] - '0') / 10m;
        else if (fractionDigits.Length == 2)
            value += (fractionDigits[0] - '0') / 10m + (fractionDigits[1] - '0') / 100m;

        if (!hasAny && fractionDigits.Length == 0) return false;

        cents = (long)Math.Round(value * 100m, MidpointRounding.AwayFromZero);
        return cents > 0;
    }

    private static bool Digital(char ch, out int digit) => Digits.TryGetValue(ch, out digit);
}
