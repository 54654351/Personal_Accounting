using Personal_Accounting.Models;

namespace Personal_Accounting.Data;

public class TagRepository
{
    private readonly AppDatabase _db;

    public TagRepository(AppDatabase db) => _db = db;

    public async Task<List<Tag>> GetAllAsync()
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync("SELECT Id, Name FROM Tag ORDER BY Id",
            r => new Tag { Id = r.GetInt64(0), Name = r.GetStringOrEmpty(1) });
    }

    public async Task<long> AddAsync(string name)
    {
        await using var conn = await _db.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO Tag(Name) VALUES(@n)";
        cmd.Parameters.AddWithValue("@n", name);
        await cmd.ExecuteNonQueryAsync();
        return await conn.ScalarLongAsync("SELECT last_insert_rowid()");
    }

    /// <summary>按标签统计区间内的收入与支出</summary>
    public async Task<List<(long Id, string Name, long Income, long Expense)>> GetTotalsAsync(
        long ledgerId, DateTime start, DateTime endExclusive)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync("""
            SELECT t.Id, t.Name,
                   SUM(CASE WHEN r.Type=1 THEN r.Amount ELSE 0 END) AS Inc,
                   SUM(CASE WHEN r.Type=0 THEN r.Amount ELSE 0 END) AS Exp
            FROM TxTag tt
            JOIN Tag t ON t.Id=tt.TagId
            JOIN TxRecord r ON r.Id=tt.TxId
            WHERE r.LedgerId=@l AND r.OccurredAt>=@s AND r.OccurredAt<@e
            GROUP BY t.Id, t.Name
            ORDER BY Exp DESC, Inc DESC
            """,
            r => (r.GetInt64(0), r.GetStringOrEmpty(1), r.GetInt64(2), r.GetInt64(3)),
            ("@l", ledgerId), ("@s", start.ToDbDate()), ("@e", endExclusive.ToDbDate()));
    }

    public async Task DeleteAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();
        await conn.ExecuteAsync(trans, "DELETE FROM TxTag WHERE TagId=@id", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM Tag WHERE Id=@id", ("@id", id));
        trans.Commit();
    }
}
