using Personal_Accounting.Models;

namespace Personal_Accounting.Data;

public class TagRepository
{
    private readonly AppDatabase _db;

    public TagRepository(AppDatabase db) => _db = db;

    public async Task<List<Tag>> GetAllAsync()
    {
        await _db.EnsureInitializedAsync();
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync("SELECT Id, Name, Type FROM Tag ORDER BY Id",
            r => new Tag { Id = r.GetInt64(0), Name = r.GetStringOrEmpty(1), Type = (TxType)r.GetInt32(2) });
    }

    /// <summary>按收支类型取标签，标签管理页切换「支出/收入」时用</summary>
    public async Task<List<Tag>> GetByTypeAsync(TxType type)
    {
        await _db.EnsureInitializedAsync();
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync("SELECT Id, Name, Type FROM Tag WHERE Type=@t ORDER BY Id",
            r => new Tag { Id = r.GetInt64(0), Name = r.GetStringOrEmpty(1), Type = (TxType)r.GetInt32(2) },
            ("@t", (int)type));
    }

    public async Task<long> AddAsync(string name, TxType type = TxType.Expense)
    {
        await _db.EnsureInitializedAsync();
        await using var conn = await _db.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO Tag(Name, Type) VALUES(@n, @t)";
        cmd.Parameters.AddWithValue("@n", name);
        cmd.Parameters.AddWithValue("@t", (int)type);
        await cmd.ExecuteNonQueryAsync();
        return await conn.ScalarLongAsync("SELECT last_insert_rowid()");
    }

    /// <summary>按标签统计区间内的收入与支出</summary>
    public async Task<List<(long Id, string Name, long Income, long Expense)>> GetTotalsAsync(
        long ledgerId, DateTime start, DateTime endExclusive)
    {
        await _db.EnsureInitializedAsync();
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync("""
            SELECT t.Id, t.Name,
                   SUM(CASE WHEN r.Type=1 THEN r.Amount ELSE 0 END) AS Inc,
                   SUM(CASE WHEN r.Type=0 THEN r.Amount ELSE 0 END) AS Exp
            FROM TxTag tt
            JOIN Tag t ON t.Id=tt.TagId
            JOIN TxRecord r ON r.Id=tt.TxId
            WHERE r.LedgerId=@l AND r.OccurredAt>=@s AND r.OccurredAt<@e
              AND COALESCE(r.ExcludeFromIncome,0)=0
            GROUP BY t.Id, t.Name
            ORDER BY Exp DESC, Inc DESC
            """,
            r => (r.GetInt64(0), r.GetStringOrEmpty(1), r.GetInt64(2), r.GetInt64(3)),
            ("@l", ledgerId), ("@s", start.ToDbDate()), ("@e", endExclusive.ToDbDate()));
    }

    public async Task DeleteAsync(long id)
    {
        await _db.EnsureInitializedAsync();
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();
        await conn.ExecuteAsync(trans, "DELETE FROM TxTag WHERE TagId=@id", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM Tag WHERE Id=@id", ("@id", id));
        trans.Commit();
    }
}
