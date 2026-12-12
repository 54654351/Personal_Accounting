using Microsoft.Data.Sqlite;
using Personal_Accounting.Models;

namespace Personal_Accounting.Data;

public class TransactionRepository
{
    private static int _dataVersion;

    /// <summary>数据变更版本号：任何账单写操作后自增，页面据此判断缓存是否失效，避免每次进入都重建。</summary>
    public static int DataVersion => Volatile.Read(ref _dataVersion);

    private static void BumpDataVersion() => Interlocked.Increment(ref _dataVersion);

    private readonly AppDatabase _db;

    public TransactionRepository(AppDatabase db) => _db = db;

    public async Task<List<Transaction>> GetRangeAsync(long ledgerId, DateTime start, DateTime endExclusive)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("""
            SELECT * FROM TxRecord
            WHERE LedgerId=@l AND OccurredAt>=@s AND OccurredAt<@e
            ORDER BY OccurredAt DESC, Id DESC
            """, Map, ("@l", ledgerId), ("@s", start.ToDbDate()), ("@e", endExclusive.ToDbDate()));
        await LoadTagsAsync(conn, list);
        return list;
    }

    public async Task<List<Transaction>> GetByDateAsync(long ledgerId, DateTime date)
        => await GetRangeAsync(ledgerId, date.Date, date.Date.AddDays(1));

    /// <summary>分页取某账本记录（按时间倒序），用于首页列表懒加载</summary>
    public async Task<List<Transaction>> GetPageAsync(long ledgerId, int offset, int limit)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("""
            SELECT * FROM TxRecord
            WHERE LedgerId=@l
            ORDER BY OccurredAt DESC, Id DESC
            LIMIT @take OFFSET @skip
            """, Map, ("@l", ledgerId), ("@take", limit), ("@skip", offset));
        await LoadTagsAsync(conn, list);
        return list;
    }

    /// <summary>取某账本全部记录</summary>
    public async Task<List<Transaction>> GetAllAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("""
            SELECT * FROM TxRecord
            WHERE LedgerId=@l
            ORDER BY OccurredAt DESC, Id DESC
            """, Map, ("@l", ledgerId));
        await LoadTagsAsync(conn, list);
        return list;
    }

    /// <summary>某账户相关的最近若干笔流水（含转入/转出）</summary>
    public async Task<List<Transaction>> GetByAccountAsync(long accountId, int limit = 20)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("""
            SELECT * FROM TxRecord
            WHERE AccountId=@id OR ToAccountId=@id
            ORDER BY OccurredAt DESC, Id DESC
            LIMIT @lim
            """, Map, ("@id", accountId), ("@lim", Math.Clamp(limit, 1, 500)));
        await LoadTagsAsync(conn, list);
        return list;
    }

    /// <summary>按备注模糊搜索</summary>
    public async Task<List<Transaction>> SearchByNoteAsync(long ledgerId, string keyword)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("""
            SELECT * FROM TxRecord
            WHERE LedgerId=@l AND Note LIKE @kw
            ORDER BY OccurredAt DESC, Id DESC
            LIMIT 300
            """, Map, ("@l", ledgerId), ("@kw", $"%{keyword}%"));
        await LoadTagsAsync(conn, list);
        return list;
    }

    /// <summary>
    /// 组合搜索：关键字、日期、金额、备注词、账户、分类、标签全部在 SQL 层过滤，
    /// 避免把整账本记录加载到内存后再筛选。
    /// </summary>
    public async Task<List<Transaction>> SearchAsync(
        long ledgerId,
        string keyword,
        DateTime? from,
        DateTime? to,
        long? minCents,
        long? maxCents,
        string noteFilter,
        IReadOnlyCollection<long> accountIds,
        IReadOnlyCollection<long> categoryIds,
        IReadOnlyCollection<long> tagIds,
        int limit = 1000)
    {
        var where = new List<string> { "t.LedgerId=@l" };
        var args = new List<(string Name, object? Value)> { ("@l", ledgerId) };

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            where.Add("t.Note LIKE @kw");
            args.Add(("@kw", $"%{keyword.Trim()}%"));
        }
        if (from.HasValue)
        {
            where.Add("t.OccurredAt>=@from");
            args.Add(("@from", from.Value.Date.ToDbDate()));
        }
        if (to.HasValue)
        {
            where.Add("t.OccurredAt<=@to");
            args.Add(("@to", to.Value.Date.ToDbDate()));
        }
        if (minCents.HasValue)
        {
            where.Add("t.Amount>=@min");
            args.Add(("@min", minCents.Value));
        }
        if (maxCents.HasValue)
        {
            where.Add("t.Amount<=@max");
            args.Add(("@max", maxCents.Value));
        }

        var noteWords = (noteFilter ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var i = 0; i < noteWords.Length; i++)
        {
            where.Add($"t.Note LIKE @nk{i}");
            args.Add(($"@nk{i}", $"%{noteWords[i]}%"));
        }

        if (accountIds.Count > 0)
        {
            var p = accountIds.Select((_, i) => $"@a{i}");
            where.Add($"t.AccountId IN ({string.Join(",", p)})");
            args.AddRange(accountIds.Select((id, i) => ($"@a{i}", (object?)id)));
        }
        if (categoryIds.Count > 0)
        {
            var p = categoryIds.Select((_, i) => $"@c{i}");
            where.Add($"t.CategoryId IN ({string.Join(",", p)})");
            args.AddRange(categoryIds.Select((id, i) => ($"@c{i}", (object?)id)));
        }
        if (tagIds.Count > 0)
        {
            var p = tagIds.Select((_, i) => $"@g{i}");
            where.Add($"EXISTS (SELECT 1 FROM TxTag tt WHERE tt.TxId=t.Id AND tt.TagId IN ({string.Join(",", p)}))");
            args.AddRange(tagIds.Select((id, i) => ($"@g{i}", (object?)id)));
        }

        args.Add(("@lim", Math.Clamp(limit, 1, 5000)));
        var sql = $"""
            SELECT t.* FROM TxRecord t
            WHERE {string.Join(" AND ", where)}
            ORDER BY t.OccurredAt DESC, t.Id DESC
            LIMIT @lim
            """;

        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync(sql, Map, args.ToArray());
        await LoadTagsAsync(conn, list);
        return list;
    }

    public async Task<Transaction?> GetByIdAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("SELECT * FROM TxRecord WHERE Id=@id", Map, ("@id", id));
        if (list.Count == 0) return null;
        await LoadTagsAsync(conn, list);
        return list[0];
    }

    public async Task<long> AddAsync(Transaction tx)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();
        var id = await InsertCoreAsync(conn, trans, tx);
        trans.Commit();
        BumpDataVersion();
        return id;
    }

    /// <summary>批量写入：所有账单、标签和余额变动在同一事务内完成，避免逐条开连接。</summary>
    public async Task AddRangeAsync(IEnumerable<Transaction> items)
    {
        var list = items.ToList();
        if (list.Count == 0) return;

        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();
        foreach (var tx in list)
            await InsertCoreAsync(conn, trans, tx);
        trans.Commit();
        BumpDataVersion();
    }

    private static async Task<long> InsertCoreAsync(SqliteConnection conn, SqliteTransaction trans, Transaction tx)
    {
        var now = DateTime.Now;
        tx.CreatedAt = now;
        tx.UpdatedAt = now;

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = trans;
        cmd.CommandText = """
            INSERT INTO TxRecord(LedgerId, Type, Amount, CategoryId, AccountId, ToAccountId, OccurredAt, Note, CreatedAt, UpdatedAt, ExcludeFromIncome, ExcludeFromBudget, Currency, OriginalAmount)
            VALUES(@l, @t, @a, @c, @ac, @to, @d, @note, @cr, @up, @exi, @exb, @cur, @orig)
            """;
        Bind(cmd, tx);
        await cmd.ExecuteNonQueryAsync();
        tx.Id = await conn.ScalarLongAsync(trans, "SELECT last_insert_rowid()");

        await SaveTagsAsync(conn, trans, tx.Id, tx.TagIds);
        await ApplyBalanceAsync(conn, trans, tx, 1);
        return tx.Id;
    }

    public async Task UpdateAsync(Transaction tx)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();

        var old = await GetRawAsync(conn, trans, tx.Id);
        if (old != null) await ApplyBalanceAsync(conn, trans, old, -1);

        tx.UpdatedAt = DateTime.Now;
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = trans;
        cmd.CommandText = """
            UPDATE TxRecord SET Type=@t, Amount=@a, CategoryId=@c, AccountId=@ac, ToAccountId=@to,
                OccurredAt=@d, Note=@note, UpdatedAt=@up,
                ExcludeFromIncome=@exi, ExcludeFromBudget=@exb, Currency=@cur, OriginalAmount=@orig
            WHERE Id=@id
            """;
        Bind(cmd, tx);
        cmd.Parameters.AddWithValue("@id", tx.Id);
        await cmd.ExecuteNonQueryAsync();

        await conn.ExecuteAsync(trans, "DELETE FROM TxTag WHERE TxId=@id", ("@id", tx.Id));
        await SaveTagsAsync(conn, trans, tx.Id, tx.TagIds);
        await ApplyBalanceAsync(conn, trans, tx, 1);
        trans.Commit();
        BumpDataVersion();
    }

    public async Task DeleteAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();

        var old = await GetRawAsync(conn, trans, id);
        if (old != null) await ApplyBalanceAsync(conn, trans, old, -1);

        await conn.ExecuteAsync(trans, "DELETE FROM TxTag WHERE TxId=@id", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM TxRecord WHERE Id=@id", ("@id", id));
        trans.Commit();
        BumpDataVersion();
    }

    /// <summary>区间收入/支出合计（分）。「不计入收支」的账单不参与统计。</summary>
    public async Task<(long Income, long Expense)> GetTotalsAsync(long ledgerId, DateTime start, DateTime endExclusive)
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync("""
            SELECT
                COALESCE(SUM(CASE WHEN Type=1 THEN Amount ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Type=0 THEN Amount ELSE 0 END), 0)
            FROM TxRecord
            WHERE LedgerId=@l AND OccurredAt>=@s AND OccurredAt<@e
              AND COALESCE(ExcludeFromIncome,0)=0
            """, r => (Income: r.GetInt64(0), Expense: r.GetInt64(1)),
            ("@l", ledgerId), ("@s", start.ToDbDate()), ("@e", endExclusive.ToDbDate()));
        return rows.Count > 0 ? rows[0] : (0, 0);
    }

    public async Task<Dictionary<DateTime, (long Income, long Expense)>> GetDailyTotalsAsync(
        long ledgerId, DateTime start, DateTime endExclusive)
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync("""
            SELECT OccurredAt,
                COALESCE(SUM(CASE WHEN Type=1 THEN Amount ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Type=0 THEN Amount ELSE 0 END), 0)
            FROM TxRecord
            WHERE LedgerId=@l AND OccurredAt>=@s AND OccurredAt<@e
              AND COALESCE(ExcludeFromIncome,0)=0
            GROUP BY OccurredAt
            """, r => (Date: DbDate.ParseDate(r.GetString(0)), Income: r.GetInt64(1), Expense: r.GetInt64(2)),
            ("@l", ledgerId), ("@s", start.ToDbDate()), ("@e", endExclusive.ToDbDate()));

        var map = new Dictionary<DateTime, (long, long)>();
        foreach (var (date, income, expense) in rows) map[date.Date] = (income, expense);
        return map;
    }

    /// <summary>分类统计；rollup=true 时把子分类汇总到父分类</summary>
    public async Task<List<CategoryAmount>> GetCategoryTotalsAsync(
        long ledgerId, DateTime start, DateTime endExclusive, TxType type, bool rollup)
    {
        await using var conn = await _db.OpenAsync();
        var sql = rollup
            ? """
              SELECT COALESCE(NULLIF(c.ParentId,0), c.Id) AS Cid,
                     COALESCE(pc.Name, c.Name) AS Name,
                     COALESCE(pc.Icon, c.Icon) AS Icon,
                     COALESCE(pc.Color, c.Color) AS Color,
                     SUM(t.Amount) AS Total
              FROM TxRecord t
              JOIN Category c ON c.Id = t.CategoryId
              LEFT JOIN Category pc ON pc.Id = c.ParentId
              WHERE t.LedgerId=@l AND t.Type=@type AND t.OccurredAt>=@s AND t.OccurredAt<@e
                AND COALESCE(t.ExcludeFromIncome,0)=0
              GROUP BY Cid ORDER BY Total DESC
              """
            : """
              SELECT c.Id,
                     CASE WHEN COALESCE(c.ParentId,0) > 0 AND pc.Name IS NOT NULL
                          THEN pc.Name || '-' || c.Name ELSE c.Name END AS Name,
                     c.Icon, c.Color, SUM(t.Amount) AS Total,
                     COALESCE(pc.Name, '') AS Parent
              FROM TxRecord t
              JOIN Category c ON c.Id = t.CategoryId
              LEFT JOIN Category pc ON pc.Id = c.ParentId
              WHERE t.LedgerId=@l AND t.Type=@type AND t.OccurredAt>=@s AND t.OccurredAt<@e
                AND COALESCE(t.ExcludeFromIncome,0)=0
              GROUP BY c.Id ORDER BY Total DESC
              """;

        var list = await conn.QueryAsync(sql, r => new CategoryAmount
        {
            CategoryId = r.GetInt64(0),
            Name = r.GetStringOrEmpty(1),
            Icon = r.GetStringOrEmpty(2),
            Color = r.GetStringOrEmpty(3),
            Amount = r.GetInt64(4),
            ParentName = r.GetStringOrEmpty(5),
        }, ("@l", ledgerId), ("@type", (int)type), ("@s", start.ToDbDate()), ("@e", endExclusive.ToDbDate()));

        var total = list.Sum(x => x.Amount);
        foreach (var item in list)
            item.Percent = total > 0 ? item.Amount * 100.0 / total : 0;
        return list;
    }

    public async Task<long> CountAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ScalarLongAsync("SELECT COUNT(*) FROM TxRecord WHERE LedgerId=@l", ("@l", ledgerId));
    }

    /// <summary>条数 + 最早一条日期：合成一次查询，省掉一次开连接</summary>
    public async Task<(long Count, DateTime? First)> GetSummaryAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        var rows = await conn.QueryAsync("""
            SELECT COUNT(*), MIN(OccurredAt) FROM TxRecord WHERE LedgerId=@l
            """,
            r => (Count: r.IsDBNull(0) ? 0L : r.GetInt64(0),
                  First: r.IsDBNull(1) ? (DateTime?)null : DbDate.ParseDate(r.GetString(1))),
            ("@l", ledgerId));
        return rows.Count > 0 ? rows[0] : (0L, null);
    }

    public async Task<int> GetActiveDaysAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        return (int)await conn.ScalarLongAsync(
            "SELECT COUNT(DISTINCT OccurredAt) FROM TxRecord WHERE LedgerId=@l", ("@l", ledgerId));
    }

    public async Task<DateTime?> GetFirstDateAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("""
            SELECT MIN(OccurredAt) FROM TxRecord WHERE LedgerId=@l
            """, r => r.IsDBNull(0) ? (DateTime?)null : DbDate.ParseDate(r.GetString(0)), ("@l", ledgerId));
        return list.Count > 0 ? list[0] : null;
    }

    private static Transaction Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(r.GetOrdinal("Id")),
        LedgerId = r.GetInt64(r.GetOrdinal("LedgerId")),
        Type = (TxType)r.GetInt64(r.GetOrdinal("Type")),
        Amount = r.GetInt64(r.GetOrdinal("Amount")),
        CategoryId = r.GetInt64(r.GetOrdinal("CategoryId")),
        AccountId = r.GetInt64(r.GetOrdinal("AccountId")),
        ToAccountId = r.GetInt64(r.GetOrdinal("ToAccountId")),
        OccurredAt = DbDate.ParseDate(r.GetString(r.GetOrdinal("OccurredAt"))),
        Note = r.GetStringOrEmpty("Note"),
        CreatedAt = DbDate.ParseTime(r.GetStringOrEmpty("CreatedAt")),
        UpdatedAt = DbDate.ParseTime(r.GetStringOrEmpty("UpdatedAt")),
        ExcludeFromIncome = GetBool(r, "ExcludeFromIncome"),
        ExcludeFromBudget = GetBool(r, "ExcludeFromBudget"),
        Currency = GetString(r, "Currency"),
        OriginalAmount = GetLong(r, "OriginalAmount"),
    };

    /// <summary>
    /// 安全读取新增列：从旧备份恢复后、初始化补列完成前的窗口内，SELECT * 可能仍没有这两列。
    /// </summary>
    private static bool GetBool(SqliteDataReader r, string column)
    {
        for (var i = 0; i < r.FieldCount; i++)
        {
            if (string.Equals(r.GetName(i), column, StringComparison.OrdinalIgnoreCase))
                return !r.IsDBNull(i) && r.GetInt64(i) != 0;
        }
        return false;
    }

    private static long GetLong(SqliteDataReader r, string column)
    {
        for (var i = 0; i < r.FieldCount; i++)
        {
            if (string.Equals(r.GetName(i), column, StringComparison.OrdinalIgnoreCase))
                return r.IsDBNull(i) ? 0 : r.GetInt64(i);
        }
        return 0;
    }

    private static string GetString(SqliteDataReader r, string column)
    {
        for (var i = 0; i < r.FieldCount; i++)
        {
            if (string.Equals(r.GetName(i), column, StringComparison.OrdinalIgnoreCase))
                return r.IsDBNull(i) ? "" : r.GetString(i);
        }
        return "";
    }

    private static void Bind(SqliteCommand cmd, Transaction tx)
    {
        cmd.Parameters.AddWithValue("@l", tx.LedgerId);
        cmd.Parameters.AddWithValue("@t", (int)tx.Type);
        cmd.Parameters.AddWithValue("@a", tx.Amount);
        cmd.Parameters.AddWithValue("@c", tx.CategoryId);
        cmd.Parameters.AddWithValue("@ac", tx.AccountId);
        cmd.Parameters.AddWithValue("@to", tx.ToAccountId);
        cmd.Parameters.AddWithValue("@d", tx.OccurredAt.ToDbDate());
        cmd.Parameters.AddWithValue("@note", tx.Note ?? "");
        cmd.Parameters.AddWithValue("@cr", tx.CreatedAt.ToDbTime());
        cmd.Parameters.AddWithValue("@up", tx.UpdatedAt.ToDbTime());
        cmd.Parameters.AddWithValue("@exi", tx.ExcludeFromIncome ? 1 : 0);
        cmd.Parameters.AddWithValue("@exb", tx.ExcludeFromBudget ? 1 : 0);
        cmd.Parameters.AddWithValue("@cur", tx.Currency ?? "");
        cmd.Parameters.AddWithValue("@orig", tx.OriginalAmount);
    }

    private static async Task<Transaction?> GetRawAsync(SqliteConnection conn, SqliteTransaction trans, long id)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = trans;
        cmd.CommandText = "SELECT * FROM TxRecord WHERE Id=@id";
        cmd.Parameters.AddWithValue("@id", id);
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    private static async Task LoadTagsAsync(SqliteConnection conn, List<Transaction> list)
    {
        if (list.Count == 0) return;
        var map = list.ToDictionary(x => x.Id);

        // 分批查询，避免把成千上万个 Id 拼成一条超长 SQL。
        const int batchSize = 200;
        var ids = list.Select(x => x.Id).ToList();
        for (var offset = 0; offset < ids.Count; offset += batchSize)
        {
            var batch = ids.Skip(offset).Take(batchSize).ToList();
            var placeholders = string.Join(",", batch.Select((_, i) => $"@id{i}"));
            var rows = await conn.QueryAsync($"SELECT TxId, TagId FROM TxTag WHERE TxId IN ({placeholders})",
                r => (TxId: r.GetInt64(0), TagId: r.GetInt64(1)),
                batch.Select((id, i) => ($"@id{i}", (object?)id)).ToArray());
            foreach (var (txId, tagId) in rows)
                if (map.TryGetValue(txId, out var tx)) tx.TagIds.Add(tagId);
        }
    }

    private static async Task SaveTagsAsync(SqliteConnection conn, SqliteTransaction trans, long txId, List<long> tagIds)
    {
        foreach (var tagId in tagIds.Distinct())
        {
            await conn.ExecuteAsync(trans, "INSERT OR IGNORE INTO TxTag(TxId, TagId) VALUES(@t, @g)",
                ("@t", txId), ("@g", tagId));
        }
    }

    /// <summary>sign=1 应用余额变化，sign=-1 回滚余额变化</summary>
    private static async Task ApplyBalanceAsync(SqliteConnection conn, SqliteTransaction trans, Transaction tx, int sign)
    {
        // 信用卡的 Balance 表示欠款（正数），支出增加欠款、还款减少欠款，方向与普通账户相反。
        var fromCredit = await IsCreditAccountAsync(conn, trans, tx.AccountId);
        var toCredit = tx.ToAccountId > 0 && await IsCreditAccountAsync(conn, trans, tx.ToAccountId);

        switch (tx.Type)
        {
            case TxType.Expense:
                await conn.ExecuteAsync(trans,
                    fromCredit
                        ? "UPDATE Account SET Balance=Balance+@a WHERE Id=@id"
                        : "UPDATE Account SET Balance=Balance-@a WHERE Id=@id",
                    ("@a", tx.Amount * sign), ("@id", tx.AccountId));
                break;
            case TxType.Income:
                await conn.ExecuteAsync(trans,
                    fromCredit
                        ? "UPDATE Account SET Balance=Balance-@a WHERE Id=@id"
                        : "UPDATE Account SET Balance=Balance+@a WHERE Id=@id",
                    ("@a", tx.Amount * sign), ("@id", tx.AccountId));
                break;
            case TxType.Transfer:
                await conn.ExecuteAsync(trans,
                    fromCredit
                        ? "UPDATE Account SET Balance=Balance+@a WHERE Id=@id"
                        : "UPDATE Account SET Balance=Balance-@a WHERE Id=@id",
                    ("@a", tx.Amount * sign), ("@id", tx.AccountId));
                if (tx.ToAccountId > 0)
                    await conn.ExecuteAsync(trans,
                        toCredit
                            ? "UPDATE Account SET Balance=Balance-@a WHERE Id=@id"
                            : "UPDATE Account SET Balance=Balance+@a WHERE Id=@id",
                        ("@a", tx.Amount * sign), ("@id", tx.ToAccountId));
                break;
        }
    }

    private static async Task<bool> IsCreditAccountAsync(SqliteConnection conn, SqliteTransaction trans, long accountId)
    {
        if (accountId <= 0) return false;
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = trans;
        cmd.CommandText = "SELECT Kind FROM Account WHERE Id=@id";
        cmd.Parameters.AddWithValue("@id", accountId);
        var value = await cmd.ExecuteScalarAsync();
        return value is long kind && kind == (long)AccountKind.CreditCard;
    }
}
