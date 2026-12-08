using Microsoft.Data.Sqlite;
using Personal_Accounting.Models;

namespace Personal_Accounting.Data;

public class CategoryRepository
{
    private static int _dataVersion;

    /// <summary>分类写操作计数：页面据此判断缓存的图标/名称是否过期</summary>
    public static int DataVersion => Volatile.Read(ref _dataVersion);

    private static void BumpDataVersion() => Interlocked.Increment(ref _dataVersion);

    private readonly AppDatabase _db;

    public CategoryRepository(AppDatabase db) => _db = db;

    public async Task<List<Category>> GetAllAsync()
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync(
            "SELECT * FROM Category ORDER BY Type, ParentId, SortOrder, Id", Map);
    }

    /// <summary>按账本过滤：OnlyLedgerId=0 的通用分类 + OnlyLedgerId=ledgerId 的专属分类</summary>
    public async Task<List<Category>> GetByLedgerAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync(
            "SELECT * FROM Category WHERE OnlyLedgerId=0 OR OnlyLedgerId=@l ORDER BY Type, ParentId, SortOrder, Id",
            Map, ("@l", ledgerId));
    }

    public async Task<List<Category>> GetByTypeAsync(TxType type)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync(
            "SELECT * FROM Category WHERE Type=@t ORDER BY ParentId, SortOrder, Id",
            Map, ("@t", (int)type));
    }

    public async Task<Category?> GetByIdAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("SELECT * FROM Category WHERE Id=@id", Map, ("@id", id));
        return list.Count > 0 ? list[0] : null;
    }

    public async Task<long> AddAsync(Category category)
    {
        await using var conn = await _db.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Category(Name, ParentId, Icon, DarkIcon, Color, Type, SortOrder, IsPreset, OnlyLedgerId)
            VALUES(@n, @p, @i, @di, @c, @t, @o, 0, @l)
            """;
        BindAdd(cmd, category);
        await cmd.ExecuteNonQueryAsync();
        var id = await conn.ScalarLongAsync("SELECT last_insert_rowid()");
        BumpDataVersion();
        return id;
    }

    public async Task UpdateAsync(Category category)
    {
        await using var conn = await _db.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Category SET
                Name=@n, ParentId=@p, Icon=@i, DarkIcon=@di, Color=@c,
                Type=@t, SortOrder=@o, OnlyLedgerId=@l
            WHERE Id=@id
            """;
        BindAdd(cmd, category);
        cmd.Parameters.AddWithValue("@id", category.Id);
        await cmd.ExecuteNonQueryAsync();
        BumpDataVersion();
    }

    public async Task RenameAsync(long id, string name)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Category SET Name=@n WHERE Id=@id", ("@n", name), ("@id", id));
        BumpDataVersion();
    }

    /// <summary>批量更新排序：items 需已带新的 SortOrder</summary>
    public async Task UpdateSortOrderAsync(IEnumerable<Category> items)
    {
        await using var conn = await _db.OpenAsync();
        using var tx = conn.BeginTransaction();
        foreach (var c in items)
            await conn.ExecuteAsync(tx, "UPDATE Category SET SortOrder=@o WHERE Id=@id", ("@o", c.SortOrder), ("@id", c.Id));
        tx.Commit();
        BumpDataVersion();
    }

    /// <summary>
    /// 恢复系统预设分类：删除所有自定义分类，并把引用它们的账单/周期规则迁到「其他」分类。
    /// 与界面提示「删除所有自定义分类，并恢复初始预设分类」保持一致。
    /// </summary>
    public async Task ResetPresetAsync()
    {
        var all = await GetAllAsync();
        var custom = all.Where(c => !c.IsPreset).ToList();
        await using var conn = await _db.OpenAsync();
        var presetCount = await conn.ScalarLongAsync("SELECT COUNT(*) FROM Category WHERE IsPreset=1");
        if (custom.Count == 0 && presetCount > 0) return;

        var otherExpenseId = all.FirstOrDefault(c => c.IsPreset && c.Type == TxType.Expense && c.Name.Contains("其他"))?.Id ?? 0;
        var otherIncomeId = all.FirstOrDefault(c => c.IsPreset && c.Type == TxType.Income && c.Name.Contains("其他"))?.Id ?? 0;

        using var tx = conn.BeginTransaction();

        foreach (var type in new[] { TxType.Expense, TxType.Income })
        {
            var ids = custom.Where(c => c.Type == type).Select(c => c.Id).ToList();
            if (ids.Count == 0) continue;

            var target = type == TxType.Expense ? otherExpenseId : otherIncomeId;
            if (target == 0) continue;

            var placeholders = string.Join(",", ids.Select((_, i) => $"@cid{i}"));
            var parameters = ids.Select((id, i) => ($"@cid{i}", (object?)id)).Append(("@to", (object?)target)).ToArray();
            await conn.ExecuteAsync(tx,
                $"UPDATE TxRecord SET CategoryId=@to WHERE CategoryId IN ({placeholders})", parameters);
            await conn.ExecuteAsync(tx,
                $"UPDATE RecurringBill SET CategoryId=@to WHERE CategoryId IN ({placeholders})", parameters);
        }

        var allIds = custom.Select(c => c.Id).ToList();
        if (allIds.Count > 0)
        {
            var allPlaceholders = string.Join(",", allIds.Select((_, i) => $"@cid{i}"));
            await conn.ExecuteAsync(tx,
                $"DELETE FROM SmartKeyword WHERE CategoryId IN ({allPlaceholders})",
                allIds.Select((id, i) => ($"@cid{i}", (object?)id)).ToArray());
            await conn.ExecuteAsync(tx,
                $"DELETE FROM Category WHERE Id IN ({allPlaceholders})",
                allIds.Select((id, i) => ($"@cid{i}", (object?)id)).ToArray());
        }

        // 旧版本可能删掉了预设分类；仅当预设为空时重新播种，避免重复与 Id 漂移。
        if (presetCount == 0)
            await AppDatabase.SeedCategoriesOnlyAsync(conn, tx);

        tx.Commit();
        BumpDataVersion();
    }

    public async Task<long> GetUsageAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ScalarLongAsync("""
            SELECT COUNT(*) FROM TxRecord
            WHERE CategoryId=@id OR CategoryId IN (SELECT Id FROM Category WHERE ParentId=@id)
            """, ("@id", id));
    }

    public async Task DeleteAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();
        // 周期规则可能引用该分类（或其子分类），清空后生成逻辑会停用规则而不是继续产生脏数据。
        await conn.ExecuteAsync(trans, """
            UPDATE RecurringBill SET CategoryId=0
            WHERE CategoryId=@id OR CategoryId IN (SELECT Id FROM Category WHERE ParentId=@id)
            """, ("@id", id));
        // 自定义智能分类里指向它的规则也一并清掉，避免留下无效映射
        await conn.ExecuteAsync(trans, """
            DELETE FROM SmartKeyword
            WHERE CategoryId=@id OR CategoryId IN (SELECT Id FROM Category WHERE ParentId=@id)
            """, ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM Category WHERE ParentId=@id", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM Category WHERE Id=@id", ("@id", id));
        trans.Commit();
        BumpDataVersion();
    }

    /// <summary>把 fromId（及其所有子分类）的账单和周期规则转移到 toId</summary>
    public async Task<int> MoveUsageAsync(long fromId, long toId)
    {
        await using var conn = await _db.OpenAsync();
        var parentIds = new[] { fromId };
        var all = await GetAllAsync();
        var ids = parentIds.Concat(all.Where(c => c.ParentId == fromId).Select(c => c.Id)).ToArray();
        var placeholders = string.Join(",", ids.Select((_, i) => $"@cid{i}"));
        var args = ids.Select((id, i) => ($"@cid{i}", (object?)id)).Append(("@to", (object?)toId)).ToArray();

        using var tx = conn.BeginTransaction();
        var moved = await conn.ExecuteAsync(tx,
            $"UPDATE TxRecord SET CategoryId=@to WHERE CategoryId IN ({placeholders})", args);
        await conn.ExecuteAsync(tx,
            $"UPDATE RecurringBill SET CategoryId=@to WHERE CategoryId IN ({placeholders})", args);
        tx.Commit();
        BumpDataVersion();
        return moved;
    }

    private static void BindAdd(SqliteCommand cmd, Category c)
    {
        cmd.Parameters.AddWithValue("@n", c.Name);
        cmd.Parameters.AddWithValue("@p", c.ParentId);
        cmd.Parameters.AddWithValue("@i", c.Icon ?? "");
        cmd.Parameters.AddWithValue("@di", c.DarkIcon ?? "");
        cmd.Parameters.AddWithValue("@c", c.Color ?? "#67B39F");
        cmd.Parameters.AddWithValue("@t", (int)c.Type);
        cmd.Parameters.AddWithValue("@o", c.SortOrder);
        cmd.Parameters.AddWithValue("@l", c.OnlyLedgerId);
    }

    private static Category Map(SqliteDataReader r)
    {
        int GetInt(string col) => r.GetInt32(r.GetOrdinal(col));
        long GetLong(string col) => r.GetInt64(r.GetOrdinal(col));
        string GetStr(string col) => r.IsDBNull(r.GetOrdinal(col)) ? "" : r.GetString(r.GetOrdinal(col));
        return new Category
        {
            Id = GetLong("Id"),
            Name = GetStr("Name"),
            ParentId = GetLong("ParentId"),
            Icon = GetStr("Icon"),
            DarkIcon = GetStr("DarkIcon"),
            Color = GetStr("Color"),
            Type = (TxType)GetInt("Type"),
            SortOrder = GetInt("SortOrder"),
            IsPreset = GetInt("IsPreset") == 1,
            OnlyLedgerId = GetLong("OnlyLedgerId"),
        };
    }
}
