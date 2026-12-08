using Microsoft.Data.Sqlite;
using Personal_Accounting.Models;

namespace Personal_Accounting.Data;

/// <summary>自定义智能分类（关键词 → 分类）仓储</summary>
public class SmartKeywordRepository
{
    private static int _dataVersion;

    /// <summary>写操作计数：页面据此判断缓存是否过期</summary>
    public static int DataVersion => Volatile.Read(ref _dataVersion);

    private static void BumpDataVersion() => Interlocked.Increment(ref _dataVersion);

    private readonly AppDatabase _db;

    public SmartKeywordRepository(AppDatabase db) => _db = db;

    public async Task<List<SmartKeyword>> GetAllAsync()
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync(
            "SELECT * FROM SmartKeyword ORDER BY Id DESC", Map);
    }

    public async Task<SmartKeyword?> GetByIdAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("SELECT * FROM SmartKeyword WHERE Id=@id", Map, ("@id", id));
        return list.Count > 0 ? list[0] : null;
    }

    public async Task<long> AddAsync(SmartKeyword item)
    {
        await using var conn = await _db.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO SmartKeyword(Keywords, CategoryId, CreatedAt, UpdatedAt)
            VALUES(@k, @c, @cr, @up)
            """;
        cmd.Parameters.AddWithValue("@k", item.Keywords);
        cmd.Parameters.AddWithValue("@c", item.CategoryId);
        cmd.Parameters.AddWithValue("@cr", DateTime.Now.ToDbTime());
        cmd.Parameters.AddWithValue("@up", DateTime.Now.ToDbTime());
        await cmd.ExecuteNonQueryAsync();

        var id = await conn.ScalarLongAsync("SELECT last_insert_rowid()");
        item.Id = id;
        BumpDataVersion();
        return id;
    }

    public async Task UpdateAsync(SmartKeyword item)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            "UPDATE SmartKeyword SET Keywords=@k, CategoryId=@c, UpdatedAt=@up WHERE Id=@id",
            ("@k", item.Keywords), ("@c", item.CategoryId),
            ("@up", DateTime.Now.ToDbTime()), ("@id", item.Id));
        BumpDataVersion();
    }

    public async Task DeleteAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("DELETE FROM SmartKeyword WHERE Id=@id", ("@id", id));
        BumpDataVersion();
    }

    /// <summary>分类被删除时清掉指向它的规则，避免留下无效映射</summary>
    public async Task DeleteByCategoryAsync(long categoryId)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("DELETE FROM SmartKeyword WHERE CategoryId=@c", ("@c", categoryId));
        BumpDataVersion();
    }

    private static SmartKeyword Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(r.GetOrdinal("Id")),
        Keywords = r.GetStringOrEmpty("Keywords"),
        CategoryId = r.GetInt64(r.GetOrdinal("CategoryId")),
        CreatedAt = DbDate.ParseTime(r.GetStringOrEmpty("CreatedAt")),
        UpdatedAt = DbDate.ParseTime(r.GetStringOrEmpty("UpdatedAt")),
    };
}
