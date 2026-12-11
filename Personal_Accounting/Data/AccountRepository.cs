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

    /// <summary>只取未隐藏的账户，供记账等选择账户的场景使用</summary>
    public async Task<List<Account>> GetVisibleAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync(
            "SELECT * FROM Account WHERE LedgerId=@l AND IsHidden=0 ORDER BY SortOrder, Id",
            Map, ("@l", ledgerId));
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
            INSERT INTO Account(LedgerId, Name, ShortName, Kind, SubType, Balance, Principal, SettledAmount,
                Icon, DarkIcon, CardNo, GroupId, CreditLimit, Note, SortOrder, IncludeInNetAssets, IsHidden, CreatedAt)
            VALUES(@l, @n, @sn, @k, @st, @b, @p, @sa, @i, @di, @cn, @g, @cl, @note, @o, @inc, @hid, @c)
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
            UPDATE Account SET Name=@n, ShortName=@sn, Kind=@k, SubType=@st, Balance=@b, Principal=@p,
                SettledAmount=@sa, Icon=@i, DarkIcon=@di, CardNo=@cn, GroupId=@g, CreditLimit=@cl,
                Note=@note, SortOrder=@o, IncludeInNetAssets=@inc, IsHidden=@hid
            WHERE Id=@id
            """;
        Bind(cmd, account);
        cmd.Parameters.AddWithValue("@id", account.Id);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task SetHiddenAsync(long id, bool hidden)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE Account SET IsHidden=@h WHERE Id=@id",
            ("@h", hidden ? 1 : 0), ("@id", id));
    }

    /// <summary>按传入顺序批量保存账户排序与归属分组</summary>
    public async Task SaveOrderAsync(IReadOnlyList<Account> ordered)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();
        for (var i = 0; i < ordered.Count; i++)
        {
            var a = ordered[i];
            await conn.ExecuteAsync(trans, "UPDATE Account SET SortOrder=@o, GroupId=@g WHERE Id=@id",
                ("@o", i), ("@g", a.GroupId), ("@id", a.Id));
        }
        trans.Commit();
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

    // ---- 账户分组 ----

    public async Task<List<AccountGroup>> GetGroupsAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync(
            "SELECT * FROM AccountGroup WHERE LedgerId=@l ORDER BY SortOrder, Id", r => new AccountGroup
            {
                Id = r.GetInt64(r.GetOrdinal("Id")),
                LedgerId = r.GetInt64(r.GetOrdinal("LedgerId")),
                Name = r.GetStringOrEmpty("Name"),
                SortOrder = (int)r.GetInt64(r.GetOrdinal("SortOrder")),
            }, ("@l", ledgerId));
    }

    public async Task<long> AddGroupAsync(long ledgerId, string name)
    {
        await using var conn = await _db.OpenAsync();
        var sort = (int)await conn.ScalarLongAsync(
            "SELECT COALESCE(MAX(SortOrder)+1, 0) FROM AccountGroup WHERE LedgerId=@l", ("@l", ledgerId));
        await conn.ExecuteAsync(
            "INSERT INTO AccountGroup(LedgerId, Name, SortOrder) VALUES(@l, @n, @o)",
            ("@l", ledgerId), ("@n", name), ("@o", sort));
        return await conn.ScalarLongAsync("SELECT last_insert_rowid()");
    }

    public async Task RenameGroupAsync(long id, string name)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE AccountGroup SET Name=@n WHERE Id=@id", ("@n", name), ("@id", id));
    }

    /// <summary>删除分组：组内账户回落到未分组，再删除分组本身</summary>
    public async Task DeleteGroupAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();
        await conn.ExecuteAsync(trans, "UPDATE Account SET GroupId=0 WHERE GroupId=@id", ("@id", id));
        await conn.ExecuteAsync(trans, "DELETE FROM AccountGroup WHERE Id=@id", ("@id", id));
        trans.Commit();
    }

    public async Task SaveGroupOrderAsync(IReadOnlyList<AccountGroup> ordered)
    {
        await using var conn = await _db.OpenAsync();
        using var trans = conn.BeginTransaction();
        for (var i = 0; i < ordered.Count; i++)
            await conn.ExecuteAsync(trans, "UPDATE AccountGroup SET SortOrder=@o WHERE Id=@id",
                ("@o", i), ("@id", ordered[i].Id));
        trans.Commit();
    }

    private static void Bind(SqliteCommand cmd, Account a)
    {
        cmd.Parameters.AddWithValue("@l", a.LedgerId);
        cmd.Parameters.AddWithValue("@n", a.Name);
        cmd.Parameters.AddWithValue("@sn", a.ShortName ?? "");
        cmd.Parameters.AddWithValue("@k", (int)a.Kind);
        cmd.Parameters.AddWithValue("@st", a.SubType ?? "");
        cmd.Parameters.AddWithValue("@b", a.Balance);
        cmd.Parameters.AddWithValue("@p", a.Principal);
        cmd.Parameters.AddWithValue("@sa", a.SettledAmount);
        cmd.Parameters.AddWithValue("@i", a.Icon ?? "");
        cmd.Parameters.AddWithValue("@di", a.DarkIcon ?? "");
        cmd.Parameters.AddWithValue("@cn", a.CardNo ?? "");
        cmd.Parameters.AddWithValue("@g", a.GroupId);
        cmd.Parameters.AddWithValue("@cl", a.CreditLimit);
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
        ShortName = r.GetStringOrEmpty("ShortName"),
        Kind = (AccountKind)r.GetInt64(r.GetOrdinal("Kind")),
        SubType = r.GetStringOrEmpty("SubType"),
        Balance = r.GetInt64(r.GetOrdinal("Balance")),
        Principal = r.GetInt64(r.GetOrdinal("Principal")),
        SettledAmount = r.GetInt64(r.GetOrdinal("SettledAmount")),
        Icon = r.GetStringOrEmpty("Icon"),
        DarkIcon = r.GetStringOrEmpty("DarkIcon"),
        CardNo = r.GetStringOrEmpty("CardNo"),
        GroupId = r.GetInt64(r.GetOrdinal("GroupId")),
        CreditLimit = r.GetInt64(r.GetOrdinal("CreditLimit")),
        Note = r.GetStringOrEmpty("Note"),
        SortOrder = (int)r.GetInt64(r.GetOrdinal("SortOrder")),
        IncludeInNetAssets = r.GetInt64(r.GetOrdinal("IncludeInNetAssets")) == 1,
        IsHidden = r.GetInt64(r.GetOrdinal("IsHidden")) == 1,
        CreatedAt = DbDate.ParseTime(r.GetStringOrEmpty("CreatedAt")),
    };
}
