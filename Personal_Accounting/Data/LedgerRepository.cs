using Personal_Accounting.Models;

namespace Personal_Accounting.Data;

public class LedgerRepository
{
    private readonly AppDatabase _db;

    public LedgerRepository(AppDatabase db) => _db = db;

    public async Task<List<Ledger>> GetAllAsync()
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync("SELECT * FROM Ledger ORDER BY IsDefault DESC, Id",
            r => new Ledger
            {
                Id = r.GetInt64(r.GetOrdinal("Id")),
                Name = r.GetStringOrEmpty("Name"),
                IsDefault = r.GetInt64(r.GetOrdinal("IsDefault")) == 1,
                CreatedAt = DbDate.ParseTime(r.GetStringOrEmpty("CreatedAt")),
            });
    }

    public async Task<long> AddAsync(string name)
    {
        await using var conn = await _db.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO Ledger(Name, IsDefault, CreatedAt) VALUES(@n, 0, @c)";
        cmd.Parameters.AddWithValue("@n", name);
        cmd.Parameters.AddWithValue("@c", DateTime.Now.ToDbTime());
        await cmd.ExecuteNonQueryAsync();
        return await conn.ScalarLongAsync("SELECT last_insert_rowid()");
    }

    public async Task RenameAsync(long id, string name)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Ledger SET Name=@n WHERE Id=@id", ("@n", name), ("@id", id));
    }

    public async Task<bool> ExistsAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ScalarLongAsync("SELECT COUNT(*) FROM Ledger WHERE Id=@id", ("@id", id)) > 0;
    }

    public async Task DeleteAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();

        // 账单、账户、预算、周期规则必须一起清理，否则残留规则仍会为已删除账本生成账单。
        await conn.ExecuteAsync(trans, "DELETE FROM TxTag WHERE TxId IN (SELECT Id FROM TxRecord WHERE LedgerId=@id)", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM TxRecord WHERE LedgerId=@id", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM Account WHERE LedgerId=@id", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM Budget WHERE LedgerId=@id", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM RecurringBill WHERE LedgerId=@id", ("@id", id));

        // 若删除的是默认账本，把剩余最早的一个设为默认，避免默认账本指向不存在的记录。
        var wasDefault = await conn.ScalarLongAsync(trans, "SELECT COUNT(*) FROM Ledger WHERE Id=@id AND IsDefault=1", ("@id", id)) > 0;
        await conn.ExecuteAsync(trans, "DELETE FROM Ledger WHERE Id=@id", ("@id", id));
        if (wasDefault)
            await conn.ExecuteAsync(trans, """
                UPDATE Ledger SET IsDefault=1 WHERE Id=(SELECT Id FROM Ledger ORDER BY Id LIMIT 1)
                """);

        trans.Commit();
    }
}
