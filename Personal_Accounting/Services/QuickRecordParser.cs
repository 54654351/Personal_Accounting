using System.Text.RegularExpressions;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.Services;

/// <summary>一句话记账的解析结果</summary>
public class QuickRecord
{
    public TxType Type { get; set; } = TxType.Expense;
    public long Amount { get; set; }
    public long CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public long AccountId { get; set; }
    public long ToAccountId { get; set; }
    public string AccountName { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public string Note { get; set; } = "";
    public string RawText { get; set; } = "";
    public bool HasAmount => Amount > 0;
}

/// <summary>
/// 自然语言记账：解析「午餐12」「昨天打车20元」「工资卡收入10元」「支付宝转到微信15元」等
/// </summary>
public class QuickRecordParser
{
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;
    private readonly SmartKeywordRepository _keywords;
    private readonly LedgerContext _ledger;

    public QuickRecordParser(CategoryRepository categories, AccountRepository accounts,
        SmartKeywordRepository keywords, LedgerContext ledger)
    {
        _categories = categories;
        _accounts = accounts;
        _keywords = keywords;
        _ledger = ledger;
    }

    private static readonly Regex NumberRegex = new(@"\d+(?:\.\d{1,2})?", RegexOptions.Compiled);
    private static readonly Regex FullDateRegex = new(@"(\d{4})[-/年](\d{1,2})[-/月](\d{1,2})[日号]?", RegexOptions.Compiled);
    private static readonly Regex MonthDayRegex = new(@"(\d{1,2})月(\d{1,2})[日号]", RegexOptions.Compiled);
    private static readonly Regex MonthOnlyRegex = new(@"\d{1,2}月", RegexOptions.Compiled);
    private static readonly Regex ClockRegex = new(@"\d{1,2}[点时](半|\d{1,2}分?)?", RegexOptions.Compiled);
    private static readonly Regex WeekRegex = new(@"(上|本|这|下)?(?:周|星期|礼拜)([一二三四五六日天])", RegexOptions.Compiled);

    public async Task<QuickRecord> ParseAsync(string? raw)
    {
        var result = new QuickRecord { RawText = (raw ?? "").Trim() };
        var text = result.RawText;
        if (text.Length == 0) return result;

        var date = ExtractDate(text, out var dateToken);
        result.Date = date;

        var ledgerId = await _ledger.EnsureValidAsync();
        var accounts = await _accounts.GetAllAsync(ledgerId);
        var categories = await _categories.GetAllAsync();

        // 类型
        var type = DetectType(text);

        // 金额
        var cleaned = StripDateWords(text, dateToken);
        result.Amount = ExtractAmount(cleaned, out var amountToken);
        if (result.Amount <= 0) return result;

        // 账户（按在句子中出现的顺序）
        var matchedAccounts = MatchAccounts(text, accounts);

        // 分类（转账不设分类）
        Category? category = null;
        var keyword = "";
        if (type != TxType.Transfer)
        {
            var rules = await _keywords.GetAllAsync();
            (category, keyword) = MatchCategory(text, type, categories, rules);

            // 用户自定义规则指向的是收入分类时，以规则为准
            if (category != null && category.Type != type) type = category.Type;
        }

        if (category != null)
        {
            result.CategoryId = category.Id;
            var parent = category.ParentId == 0
                ? null
                : categories.FirstOrDefault(c => c.Id == category.ParentId);
            result.CategoryName = parent == null ? category.Name : $"{parent.Name}-{category.Name}";
        }

        // 账户与转账
        if (accounts.Count > 0)
        {
            var from = matchedAccounts.Count > 0 ? matchedAccounts[0] : accounts[0];
            result.AccountId = from.Id;
            result.AccountName = from.Name;
        }

        if (type == TxType.Transfer)
        {
            var to = matchedAccounts.Count > 1
                ? matchedAccounts[1]
                : accounts.FirstOrDefault(a => a.Id != result.AccountId);
            if (to == null)
            {
                type = TxType.Expense; // 账户不足两个时按普通支出处理
            }
            else
            {
                result.ToAccountId = to.Id;
            }
        }

        result.Type = type;
        result.Note = BuildNote(text, amountToken, dateToken, matchedAccounts, keyword);
        return result;
    }

    private static TxType DetectType(string text)
    {
        if (ContainsAny(text, "转到", "转账", "转给", "转入", "转出")) return TxType.Transfer;
        if (ContainsAny(text, "发红包", "给红包", "送红包")) return TxType.Expense;
        if (ContainsAny(text, "收入", "工资", "薪水", "薪资", "奖金", "年终奖", "利息", "分红", "退款", "退货",
                "兼职", "稿费", "补贴", "收到", "收款", "进账", "报销", "理财收益", "中了"))
            return TxType.Income;
        return TxType.Expense;
    }

    private static bool ContainsAny(string text, params string[] words) =>
        words.Any(w => text.Contains(w, StringComparison.Ordinal));

    private static DateTime ExtractDate(string text, out string token)
    {
        var today = DateTime.Today;
        token = "";

        if (text.Contains("大前天")) { token = "大前天"; return today.AddDays(-3); }
        if (text.Contains("前天")) { token = "前天"; return today.AddDays(-2); }
        if (text.Contains("昨天")) { token = "昨天"; return today.AddDays(-1); }
        if (text.Contains("今天")) { token = "今天"; return today; }

        var full = FullDateRegex.Match(text);
        if (full.Success &&
            int.TryParse(full.Groups[1].Value, out var y) &&
            int.TryParse(full.Groups[2].Value, out var m) &&
            int.TryParse(full.Groups[3].Value, out var d) &&
            m is >= 1 and <= 12 && d is >= 1 and <= 31)
        {
            try
            {
                token = full.Value;
                return new DateTime(y, m, d);
            }
            catch
            {
                // 非法日期，忽略
            }
        }

        var md = MonthDayRegex.Match(text);
        if (md.Success &&
            int.TryParse(md.Groups[1].Value, out var mm) &&
            int.TryParse(md.Groups[2].Value, out var dd) &&
            mm is >= 1 and <= 12 && dd is >= 1 and <= 31)
        {
            try
            {
                token = md.Value;
                return new DateTime(today.Year, mm, dd);
            }
            catch
            {
                // 非法日期，忽略
            }
        }

        var week = WeekRegex.Match(text);
        if (week.Success)
        {
            var prefix = week.Groups[1].Value;
            var dayChar = week.Groups[2].Value[0];
            var target = dayChar switch
            {
                '一' => 1, '二' => 2, '三' => 3, '四' => 4, '五' => 5, '六' => 6,
                _ => 0,
            };
            var diff = ((int)today.DayOfWeek - target + 7) % 7;
            var date = today.AddDays(-diff);
            if (prefix == "上") date = date.AddDays(-7);
            else if (prefix == "下") date = date.AddDays(7);
            token = week.Value;
            return date;
        }

        return today;
    }

    private static string StripDateWords(string text, string dateToken)
    {
        var clean = text;
        if (!string.IsNullOrEmpty(dateToken)) clean = clean.Replace(dateToken, " ");
        clean = ClockRegex.Replace(clean, " ");
        clean = FullDateRegex.Replace(clean, " ");
        clean = MonthDayRegex.Replace(clean, " ");
        clean = MonthOnlyRegex.Replace(clean, " ");
        clean = WeekRegex.Replace(clean, " ");
        return clean;
    }

    private static long ExtractAmount(string clean, out string token)
    {
        token = "";

        Match? chosen = null;
        foreach (Match match in NumberRegex.Matches(clean))
        {
            var next = match.Index + match.Length;
            if (next < clean.Length && "元块圆毛钱¥".Contains(clean[next]))
            {
                chosen = match;
                break;
            }
        }

        var all = NumberRegex.Matches(clean);
        chosen ??= all.Count > 0 ? all[^1] : null;

        if (chosen != null && Money.TryParseToCents(chosen.Value, out var cents))
        {
            token = chosen.Value;
            return cents;
        }

        if (ChineseNumber.TryFind(clean, out var chineseCents)) return chineseCents;
        return 0;
    }

    private static List<Account> MatchAccounts(string text, List<Account> accounts) =>
        accounts
            .Where(a => !string.IsNullOrWhiteSpace(a.Name) && text.Contains(a.Name, StringComparison.Ordinal))
            .OrderBy(a => text.IndexOf(a.Name, StringComparison.Ordinal))
            .ToList();

    private static (Category? Category, string Keyword) MatchCategory(string text, TxType type, List<Category> all,
        List<SmartKeyword> rules)
    {
        var pool = all.Where(c => c.Type == type).ToList();
        if (pool.Count == 0) return (null, "");

        // 0) 用户自定义的关键词规则优先级最高（长关键词优先，避免「午餐」压过「午餐肉」）
        foreach (var (keyword, categoryId) in SmartKeyword.Flatten(rules))
        {
            if (!text.Contains(keyword, StringComparison.Ordinal)) continue;
            var custom = all.FirstOrDefault(c => c.Id == categoryId);
            if (custom != null) return (custom, keyword);
        }

        foreach (var (keyword, name) in Aliases.OrderByDescending(a => a.Keyword.Length))
        {
            if (!text.Contains(keyword, StringComparison.Ordinal)) continue;
            var category = pool.FirstOrDefault(c => c.Name == name);
            if (category != null) return (category, keyword);
        }

        var direct = pool
            .Where(c => c.Name.Length >= 2 && text.Contains(c.Name, StringComparison.Ordinal))
            .OrderByDescending(c => c.ParentId != 0)
            .ThenByDescending(c => c.Name.Length)
            .FirstOrDefault();

        if (direct != null) return (direct, direct.Name);

        var fallback = pool.FirstOrDefault(c => c.Name == "其他支出")
                       ?? pool.FirstOrDefault(c => c.Name == "其他收入")
                       ?? pool.FirstOrDefault(c => c.ParentId == 0);
        return (fallback, "");
    }

    private static string BuildNote(string raw, string amountToken, string dateToken,
        List<Account> matchedAccounts, string keyword)
    {
        var note = raw;
        if (!string.IsNullOrEmpty(amountToken)) note = note.Replace(amountToken, " ");
        if (!string.IsNullOrEmpty(dateToken)) note = note.Replace(dateToken, " ");
        foreach (var account in matchedAccounts) note = note.Replace(account.Name, " ");
        if (!string.IsNullOrEmpty(keyword)) note = note.Replace(keyword, " ");

        note = ClockRegex.Replace(note, " ");
        note = FullDateRegex.Replace(note, " ");
        note = MonthDayRegex.Replace(note, " ");
        note = MonthOnlyRegex.Replace(note, " ");
        note = WeekRegex.Replace(note, " ");

        foreach (var word in Fillers) note = note.Replace(word, " ");
        note = Regex.Replace(note, @"[\s,，。.、;；:：!！?？]+", " ").Trim();

        if (note.Length > 24) note = note[..24];
        return note;
    }

    private static readonly string[] Fillers =
    {
        "收入", "支出", "花了", "花", "买了", "买", "付了", "付", "用了", "用",
        "转到", "转账", "转给", "转入", "转出", "元", "圆", "块", "钱", "的", "了",
    };

    private static readonly (string Keyword, string Category)[] Aliases =
    {
        ("早餐", "早餐"), ("早饭", "早餐"), ("豆浆", "早餐"), ("包子", "早餐"),
        ("午餐", "午餐"), ("午饭", "午餐"), ("中饭", "午餐"), ("快餐", "午餐"), ("吃饭", "午餐"),
        ("晚餐", "晚餐"), ("晚饭", "晚餐"), ("夜宵", "晚餐"), ("宵夜", "晚餐"),
        ("买菜", "生鲜食品"), ("超市", "生鲜食品"), ("菜市场", "生鲜食品"), ("生鲜", "生鲜食品"), ("水果", "生鲜食品"),
        ("零食", "零食饮料"), ("饮料", "零食饮料"), ("奶茶", "零食饮料"), ("咖啡", "零食饮料"), ("可乐", "零食饮料"),
        ("外卖", "外卖"), ("美团", "外卖"), ("饿了么", "外卖"),
        ("公交", "公交地铁"), ("地铁", "公交地铁"), ("交通卡", "公交地铁"),
        ("打车", "打车"), ("滴滴", "打车"), ("出租车", "打车"), ("网约车", "打车"),
        ("加油", "加油"), ("汽油", "加油"),
        ("停车", "停车费"),
        ("火车", "火车飞机"), ("高铁", "火车飞机"), ("飞机", "火车飞机"), ("机票", "火车飞机"),
        ("日用品", "日用品"), ("洗发水", "日用品"), ("纸巾", "日用品"),
        ("衣服", "服饰鞋包"), ("裤子", "服饰鞋包"), ("鞋", "服饰鞋包"), ("包包", "服饰鞋包"),
        ("手机", "数码电器"), ("电脑", "数码电器"), ("耳机", "数码电器"), ("数码", "数码电器"),
        ("化妆", "美妆护肤"), ("护肤", "美妆护肤"), ("面膜", "美妆护肤"),
        ("房租", "房租房贷"), ("房贷", "房租房贷"), ("租金", "房租房贷"),
        ("电费", "水电燃气"), ("水费", "水电燃气"), ("燃气", "水电燃气"), ("煤气", "水电燃气"),
        ("物业", "物业宽带"), ("宽带", "物业宽带"), ("网费", "物业宽带"),
        ("维修", "家居维修"),
        ("电影", "电影演出"), ("演出", "电影演出"), ("演唱会", "电影演出"),
        ("旅游", "旅游度假"), ("旅行", "旅游度假"), ("酒店", "旅游度假"), ("民宿", "旅游度假"),
        ("健身", "运动健身"), ("游泳", "运动健身"),
        ("游戏", "游戏充值"), ("充值", "游戏充值"),
        ("门诊", "门诊"), ("看病", "门诊"), ("挂号", "门诊"),
        ("药品", "药品"), ("买药", "药品"),
        ("体检", "体检"),
        ("保险", "保险"),
        ("书籍", "书籍"), ("买书", "书籍"), ("书", "书籍"),
        ("课程", "课程培训"), ("培训", "课程培训"), ("学费", "课程培训"),
        ("考试", "考试报名"), ("报名", "考试报名"),
        ("红包收入", "红包收入"), ("收红包", "红包收入"),
        ("红包", "红包礼金"), ("礼金", "红包礼金"), ("份子钱", "红包礼金"),
        ("请客", "请客送礼"), ("送礼", "请客送礼"), ("礼物", "请客送礼"),
        ("孝敬", "孝敬长辈"),
        ("话费", "话费"), ("手机费", "话费"),
        ("流量", "流量"),
        ("会员", "会员服务"), ("订阅", "会员服务"),
        ("猫粮", "宠物食品"), ("狗粮", "宠物食品"), ("宠物医院", "宠物医疗"), ("宠物", "宠物食品"),
        ("工资", "工资收入"), ("薪水", "工资收入"), ("薪资", "工资收入"),
        ("加班", "加班费"), ("奖金", "绩效奖金"), ("提成", "绩效奖金"),
        ("年终奖", "年终奖"), ("补贴", "节日补贴"),
        ("利息", "利息"), ("基金", "基金股票"), ("股票", "基金股票"), ("理财", "基金股票"), ("分红", "基金股票"),
        ("兼职", "兼职"), ("稿费", "稿费"),
        ("退款", "其他收入"), ("报销", "其他收入"),
    };
}
