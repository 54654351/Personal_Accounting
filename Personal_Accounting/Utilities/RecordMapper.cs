using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.Utilities;

public static class RecordMapper
{
    public static Category? Find(long categoryId, IReadOnlyList<Category> categories) =>
        categories.FirstOrDefault(c => c.Id == categoryId);

    public static string CategoryTitle(long categoryId, IReadOnlyList<Category> categories)
    {
        var child = Find(categoryId, categories);
        if (child == null) return "未分类";
        if (child.ParentId == 0) return child.Name;
        var parent = Find(child.ParentId, categories);
        return parent == null ? child.Name : $"{parent.Name}-{child.Name}";
    }

    public static TransactionItem ToItem(Transaction tx, IReadOnlyList<Category> categories, IReadOnlyList<Account> accounts)
    {
        var item = new TransactionItem
        {
            Id = tx.Id,
            CategoryId = tx.CategoryId,
            Date = tx.OccurredAt,
            Note = tx.Note,
            TimeText = tx.CreatedAt.ToString("HH:mm"),
            // 「更多设置 → 字体大小」在主项目里统一在这里读取，首页 / 日历 / 搜索三个列表直接绑定这两个字段
            TitleFontSize = DisplayPreferences.TitleFontSize,
            NoteFontSize = DisplayPreferences.NoteFontSize,
        };

        if (tx.Type == TxType.Transfer)
        {
            var from = accounts.FirstOrDefault(a => a.Id == tx.AccountId)?.Name ?? "账户";
            var to = accounts.FirstOrDefault(a => a.Id == tx.ToAccountId)?.Name ?? "账户";
            item.Icon = "🔁";
            item.Title = $"转账：{from} → {to}";
            item.AmountText = "-" + Money.Format(tx.Amount);
            item.IsExpense = true;
            item.ShowNote = false;
            return item;
        }

        var category = Find(tx.CategoryId, categories);
        item.Icon = string.IsNullOrEmpty(category?.Icon) ? "🧾" : category!.Icon;
        item.IsExpense = tx.Type == TxType.Expense;
        item.AmountText = Money.FormatSigned(tx.Amount, item.IsExpense);

        var categoryTitle = CategoryTitle(tx.CategoryId, categories);
        var note = tx.Note ?? "";
        if (DisplayPreferences.NotePriority && !string.IsNullOrWhiteSpace(note))
        {
            // 备注优先：主行显示备注、副行显示分类名（副行一定有内容）
            item.Title = note;
            item.Note = categoryTitle;
            item.ShowNote = true;
        }
        else
        {
            item.Title = categoryTitle;
            item.Note = note;
            item.ShowNote = !string.IsNullOrWhiteSpace(note);
        }
        return item;
    }

    public static string DayHeader(DateTime date)
    {
        var today = DateTime.Today;
        var week = "日一二三四五六"[(int)date.DayOfWeek];
        if (date.Date == today) return $"今天 周{week}";
        if (date.Date == today.AddDays(-1)) return $"昨天 周{week}";
        if (date.Date == today.AddDays(-2)) return $"前天 周{week}";
        return $"{date:MM月dd日} 周{week}";
    }
}
