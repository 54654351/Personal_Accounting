using System.Globalization;
using Microsoft.Maui.Storage;

namespace Personal_Accounting.Services;

/// <summary>一种币种及其手工维护的汇率（1 单位该币种 = RateToCny 元人民币）。</summary>
public sealed class CurrencyRate
{
    public string Code { get; set; } = "CNY";
    public string Name { get; set; } = "人民币";
    public string Symbol { get; set; } = "¥";
    public decimal RateToCny { get; set; } = 1m;
    public bool Enabled { get; set; } = true;

    public bool IsBase => Code == "CNY";
    public string Display => $"{Code} {Name}";
    public string RateText => RateToCny.ToString("0.####", CultureInfo.InvariantCulture);
    public string Summary => $"{Code} {Name}：1 = {RateText} 元" + (Enabled ? "" : "（未启用）");
}

/// <summary>
/// 离线多币种：不联网，汇率完全由用户在「更多设置 → 多币种 → 汇率设置」里手工维护。
/// 记账时按当前汇率折算成人民币分入库，原币金额单独保留用于展示。
/// </summary>
public static class CurrencyService
{
    private const string Key = "currency_rates_v1";

    private static List<CurrencyRate>? _cache;

    public static IReadOnlyList<CurrencyRate> All => _cache ??= Load();

    /// <summary>记账页可选的币种（至少包含人民币）。</summary>
    public static IReadOnlyList<CurrencyRate> Enabled
    {
        get
        {
            var list = All.Where(c => c.Enabled).ToList();
            if (list.All(c => !c.IsBase)) list.Insert(0, Cny);
            return list;
        }
    }

    public static CurrencyRate Cny =>
        All.FirstOrDefault(c => c.IsBase) ?? new CurrencyRate();

    public static CurrencyRate Get(string? code) =>
        All.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)) ?? Cny;

    public static void SaveRate(string code, decimal rate)
    {
        var item = All.FirstOrDefault(c => c.Code == code);
        if (item == null) return;
        item.RateToCny = rate;
        Save(All);
    }

    public static void SetEnabled(string code, bool enabled)
    {
        var item = All.FirstOrDefault(c => c.Code == code);
        if (item == null || item.IsBase) return;
        item.Enabled = enabled;
        Save(All);
    }

    public static bool AddOrUpdate(CurrencyRate rate)
    {
        var list = All.ToList();
        var index = list.FindIndex(c => string.Equals(c.Code, rate.Code, StringComparison.OrdinalIgnoreCase));
        if (index >= 0) list[index] = rate;
        else list.Add(rate);
        Save(list);
        return index < 0;
    }

    public static void Remove(string code)
    {
        var item = All.FirstOrDefault(c => c.Code == code);
        if (item == null || item.IsBase) return;
        Save(All.Where(c => c.Code != code).ToList());
    }

    public static void ResetDefaults()
    {
        Preferences.Default.Remove(Key);
        _cache = null;
        AppSettings.BumpUiVersion();
    }

    /// <summary>原币金额（分）按汇率折算为人民币分。</summary>
    public static long ToCnyCents(long amountCents, CurrencyRate rate) =>
        rate.RateToCny <= 0
            ? 0
            : (long)Math.Round(amountCents * rate.RateToCny, MidpointRounding.AwayFromZero);

    /// <summary>如「USD 12.34」</summary>
    public static string FormatOriginal(string code, long originalCents) =>
        $"{code} {originalCents / 100m:0.00}";

    public static List<CurrencyRate> Defaults() => new()
    {
        new CurrencyRate { Code = "CNY", Name = "人民币", Symbol = "¥", RateToCny = 1m, Enabled = true },
        new CurrencyRate { Code = "USD", Name = "美元", Symbol = "$", RateToCny = 7.20m, Enabled = true },
        new CurrencyRate { Code = "HKD", Name = "港币", Symbol = "HK$", RateToCny = 0.92m, Enabled = true },
        new CurrencyRate { Code = "JPY", Name = "日元", Symbol = "¥", RateToCny = 0.048m, Enabled = true },
        new CurrencyRate { Code = "EUR", Name = "欧元", Symbol = "€", RateToCny = 7.85m, Enabled = true },
        new CurrencyRate { Code = "GBP", Name = "英镑", Symbol = "£", RateToCny = 9.10m, Enabled = false },
        new CurrencyRate { Code = "KRW", Name = "韩元", Symbol = "₩", RateToCny = 0.0053m, Enabled = false },
        new CurrencyRate { Code = "AUD", Name = "澳元", Symbol = "A$", RateToCny = 4.70m, Enabled = false },
    };

    private static void Save(IEnumerable<CurrencyRate> list)
    {
        _cache = list.ToList();
        try
        {
            Preferences.Default.Set(Key, Serialize(_cache));
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("保存汇率设置失败。", ex);
        }
        AppSettings.BumpUiVersion();
    }

    private static List<CurrencyRate> Load()
    {
        try
        {
            var raw = Preferences.Default.Get(Key, "");
            var parsed = Deserialize(raw);
            if (parsed.Count > 0) return parsed;
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("读取汇率设置失败，使用默认汇率。", ex);
        }
        return Defaults();
    }

    // 用简单分隔符而不是 JSON：字段少、无嵌套，避免序列化框架在裁剪/AOT 下的差异。
    private static string Serialize(IEnumerable<CurrencyRate> list) =>
        string.Join(";", list.Select(c => string.Join("|",
            Sanitize(c.Code), Sanitize(c.Name), Sanitize(c.Symbol),
            c.RateToCny.ToString("0.####", CultureInfo.InvariantCulture), c.Enabled ? "1" : "0")));

    private static List<CurrencyRate> Deserialize(string raw)
    {
        var result = new List<CurrencyRate>();
        if (string.IsNullOrWhiteSpace(raw)) return result;

        foreach (var row in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = row.Split('|');
            if (parts.Length < 5) continue;
            if (!decimal.TryParse(parts[3], NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) || rate <= 0)
                continue;

            result.Add(new CurrencyRate
            {
                Code = parts[0].Trim().ToUpperInvariant(),
                Name = parts[1].Trim(),
                Symbol = parts[2],
                RateToCny = rate,
                Enabled = parts[4] == "1",
            });
        }

        if (result.All(c => !c.IsBase))
            result.Insert(0, new CurrencyRate());
        return result;
    }

    private static string Sanitize(string value) =>
        value.Replace("|", "/").Replace(";", "/").Trim();
}
