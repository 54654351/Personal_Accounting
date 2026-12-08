using Personal_Accounting.Models;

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
        };

        if (tx.Type == TxType.Transfer)
        {
            var from = accounts.FirstOrDefault(a => a.Id == tx.AccountId)?.Name ?? "账户";
            var to = accounts.FirstOrDefault(a => a.Id == tx.ToAccountId)?.Name ?? "账户";
            item.Icon = "🔁";
            item.Title = $"转账：{from} → {to}";
            item.AmountText = "-" + Money.Format(tx.Amount);
            item.IsExpense = true;
            return item;
        }

        var category = Find(tx.CategoryId, categories);
        item.Icon = string.IsNullOrEmpty(category?.Icon) ? "🧾" : category!.Icon;
        item.Title = CategoryTitle(tx.CategoryId, categories);
        item.IsExpense = tx.Type == TxType.Expense;
        item.AmountText = Money.FormatSigned(tx.Amount, item.IsExpense);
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
