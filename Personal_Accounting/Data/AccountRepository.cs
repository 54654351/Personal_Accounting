using Microsoft.Data.Sqlite;
using Personal_Accounting.Models;

namespace Personal_Accounting.Data;

public class AccountRepository
{
    private readonly AppDatabase _db;

    public AccountRepository(AppDatabase db) => _db = db;

    public async Task<List<Account>> GetAllAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync(
            "SELECT * FROM Account WHERE LedgerId=@l ORDER BY SortOrder, Id", Map, ("@l", ledgerId));
    }

    public async Task<Account?> GetAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("SELECT * FROM Account WHERE Id=@id", Map, ("@id", id));
        return list.Count > 0 ? list[0] : null;
    }

    public async Task<long> AddAsync(Account account)
    {
        await using var conn = await _db.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Account(LedgerId, Name, Kind, SubType, Balance, Principal, SettledAmount, Icon, Note, SortOrder, IncludeInNetAssets, IsHidden, CreatedAt)
            VALUES(@l, @n, @k, @st, @b, @p, @sa, @i, @note, @o, @inc, @hid, @c)
            """;
        Bind(cmd, account);
        cmd.Parameters.AddWithValue("@c", DateTime.Now.ToDbTime());
        await cmd.ExecuteNonQueryAsync();
        return await conn.ScalarLongAsync("SELECT last_insert_rowid()");
    }

    public async Task UpdateAsync(Account account)
    {
        await using var conn = await _db.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Account SET Name=@n, Kind=@k, SubType=@st, Balance=@b, Principal=@p, SettledAmount=@sa,
                Icon=@i, Note=@note, SortOrder=@o, IncludeInNetAssets=@inc, IsHidden=@hid
            WHERE Id=@id
            """;
        Bind(cmd, account);
        cmd.Parameters.AddWithValue("@id", account.Id);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task DeleteAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();
        await conn.ExecuteAsync(trans, "DELETE FROM TxTag WHERE TxId IN (SELECT Id FROM TxRecord WHERE AccountId=@id OR ToAccountId=@id)", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM TxRecord WHERE AccountId=@id OR ToAccountId=@id", ("@id", id));
        // 周期规则引用了账户时必须一起清理，否则会生成到不存在的账户上。
        await conn.ExecuteAsync(trans, "DELETE FROM RecurringBill WHERE AccountId=@id OR ToAccountId=@id", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM Account WHERE Id=@id", ("@id", id));
        trans.Commit();
    }

    private static void Bind(SqliteCommand cmd, Account a)
    {
        cmd.Parameters.AddWithValue("@l", a.LedgerId);
        cmd.Parameters.AddWithValue("@n", a.Name);
        cmd.Parameters.AddWithValue("@k", (int)a.Kind);
        cmd.Parameters.AddWithValue("@st", a.SubType ?? "");
        cmd.Parameters.AddWithValue("@b", a.Balance);
        cmd.Parameters.AddWithValue("@p", a.Principal);
        cmd.Parameters.AddWithValue("@sa", a.SettledAmount);
        cmd.Parameters.AddWithValue("@i", a.Icon ?? "");
        cmd.Parameters.AddWithValue("@note", a.Note ?? "");
        cmd.Parameters.AddWithValue("@o", a.SortOrder);
        cmd.Parameters.AddWithValue("@inc", a.IncludeInNetAssets ? 1 : 0);
        cmd.Parameters.AddWithValue("@hid", a.IsHidden ? 1 : 0);
    }

    private static Account Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(r.GetOrdinal("Id")),
        LedgerId = r.GetInt64(r.GetOrdinal("LedgerId")),
        Name = r.GetStringOrEmpty("Name"),
        Kind = (AccountKind)r.GetInt64(r.GetOrdinal("Kind")),
        SubType = r.GetStringOrEmpty("SubType"),
        Balance = r.GetInt64(r.GetOrdinal("Balance")),
        Principal = r.GetInt64(r.GetOrdinal("Principal")),
        SettledAmount = r.GetInt64(r.GetOrdinal("SettledAmount")),
        Icon = r.GetStringOrEmpty("Icon"),
        Note = r.GetStringOrEmpty("Note"),
        SortOrder = (int)r.GetInt64(r.GetOrdinal("SortOrder")),
        IncludeInNetAssets = r.GetInt64(r.GetOrdinal("IncludeInNetAssets")) == 1,
        IsHidden = r.GetInt64(r.GetOrdinal("IsHidden")) == 1,
        CreatedAt = DbDate.ParseTime(r.GetStringOrEmpty("CreatedAt")),
    };
}
