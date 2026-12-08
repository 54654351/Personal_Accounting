using Microsoft.Data.Sqlite;
using Personal_Accounting.Models;

namespace Personal_Accounting.Data;

public class RecurringBillRepository
{
    private readonly AppDatabase _db;

    public RecurringBillRepository(AppDatabase db) => _db = db;

    public async Task<List<RecurringBill>> GetAllAsync(long ledgerId)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync(
            "SELECT * FROM RecurringBill WHERE LedgerId=@l ORDER BY Enabled DESC, Id DESC",
            Map, ("@l", ledgerId));
    }

    public async Task<List<RecurringBill>> GetActiveAsync()
    {
        await using var conn = await _db.OpenAsync();
        return await conn.QueryAsync(
            "SELECT * FROM RecurringBill WHERE Enabled=1", Map);
    }

    public async Task<RecurringBill?> GetByIdAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        var list = await conn.QueryAsync("SELECT * FROM RecurringBill WHERE Id=@id", Map, ("@id", id));
        return list.Count > 0 ? list[0] : null;
    }

    public async Task<long> AddAsync(RecurringBill bill)
    {
        await using var conn = await _db.OpenAsync();
        var now = DateTime.Now;
        bill.CreatedAt = now;
        bill.UpdatedAt = now;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO RecurringBill(
                LedgerId, Type, Kind, RepeatMode, Interval, IntervalUnit,
                EndMode, EndDate, EndCount, StartDate, BillTimeMode, FixedHour, FixedMinute,
                CategoryId, AccountId, ToAccountId, Amount, Note, TagIds,
                IsReimbursable, ExcludeFromIncome, ExcludeFromBudget, Enabled,
                LastRunDate, GeneratedCount, CreatedAt, UpdatedAt)
            VALUES(
                @l, @t, @k, @rm, @iv, @iu,
                @em, @ed, @ec, @sd, @bt, @fh, @fm,
                @c, @a, @to, @amt, @note, @tags,
                @reim, @exi, @exb, @en,
                @lrd, @gc, @cr, @up)
            """;
        Bind(cmd, bill);
        await cmd.ExecuteNonQueryAsync();
        bill.Id = await conn.ScalarLongAsync("SELECT last_insert_rowid()");
        return bill.Id;
    }

    public async Task UpdateAsync(RecurringBill bill)
    {
        await using var conn = await _db.OpenAsync();
        bill.UpdatedAt = DateTime.Now;
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE RecurringBill SET
                Type=@t, Kind=@k, RepeatMode=@rm, Interval=@iv, IntervalUnit=@iu,
                EndMode=@em, EndDate=@ed, EndCount=@ec, StartDate=@sd,
                BillTimeMode=@bt, FixedHour=@fh, FixedMinute=@fm,
                CategoryId=@c, AccountId=@a, ToAccountId=@to, Amount=@amt, Note=@note, TagIds=@tags,
                IsReimbursable=@reim, ExcludeFromIncome=@exi, ExcludeFromBudget=@exb, Enabled=@en,
                LastRunDate=@lrd, GeneratedCount=@gc, UpdatedAt=@up
            WHERE Id=@id
            """;
        Bind(cmd, bill);
        cmd.Parameters.AddWithValue("@id", bill.Id);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>仅更新生成跟踪字段（LastRunDate / GeneratedCount）</summary>
    public async Task UpdateRunStateAsync(RecurringBill bill)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync(
            "UPDATE RecurringBill SET LastRunDate=@lrd, GeneratedCount=@gc, UpdatedAt=@up WHERE Id=@id",
            ("@lrd", bill.LastRunDate?.ToDbDate() ?? (object)DBNull.Value),
            ("@gc", bill.GeneratedCount),
            ("@up", DateTime.Now.ToDbTime()),
            ("@id", bill.Id));
    }

    public async Task SetEnabledAsync(long id, bool enabled)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("UPDATE RecurringBill SET Enabled=@e, UpdatedAt=@up WHERE Id=@id",
            ("@e", enabled ? 1 : 0), ("@up", DateTime.Now.ToDbTime()), ("@id", id));
    }

    public async Task DeleteAsync(long id)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("DELETE FROM RecurringBill WHERE Id=@id", ("@id", id));
    }

    private static void Bind(SqliteCommand cmd, RecurringBill b)
    {
        cmd.Parameters.AddWithValue("@l", b.LedgerId);
        cmd.Parameters.AddWithValue("@t", (int)b.Type);
        cmd.Parameters.AddWithValue("@k", b.Kind);
        cmd.Parameters.AddWithValue("@rm", (int)b.RepeatMode);
        cmd.Parameters.AddWithValue("@iv", b.Interval);
        cmd.Parameters.AddWithValue("@iu", (int)b.IntervalUnit);
        cmd.Parameters.AddWithValue("@em", (int)b.EndMode);
        cmd.Parameters.AddWithValue("@ed", b.EndDate?.ToDbDate() ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@ec", b.EndCount.HasValue ? (object)b.EndCount.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@sd", b.StartDate.ToDbDate());
        cmd.Parameters.AddWithValue("@bt", (int)b.BillTimeMode);
        cmd.Parameters.AddWithValue("@fh", b.FixedHour);
        cmd.Parameters.AddWithValue("@fm", b.FixedMinute);
        cmd.Parameters.AddWithValue("@c", b.CategoryId);
        cmd.Parameters.AddWithValue("@a", b.AccountId);
        cmd.Parameters.AddWithValue("@to", b.ToAccountId);
        cmd.Parameters.AddWithValue("@amt", b.Amount);
        cmd.Parameters.AddWithValue("@note", b.Note ?? "");
        cmd.Parameters.AddWithValue("@tags", b.TagIds ?? "");
        cmd.Parameters.AddWithValue("@reim", b.IsReimbursable ? 1 : 0);
        cmd.Parameters.AddWithValue("@exi", b.ExcludeFromIncome ? 1 : 0);
        cmd.Parameters.AddWithValue("@exb", b.ExcludeFromBudget ? 1 : 0);
        cmd.Parameters.AddWithValue("@en", b.Enabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@lrd", b.LastRunDate?.ToDbDate() ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@gc", b.GeneratedCount);
        cmd.Parameters.AddWithValue("@cr", b.CreatedAt.ToDbTime());
        cmd.Parameters.AddWithValue("@up", b.UpdatedAt.ToDbTime());
    }

    private static RecurringBill Map(SqliteDataReader r)
    {
        DateTime? ReadDate(string col)
        {
            var i = r.GetOrdinal(col);
            if (r.IsDBNull(i)) return null;
            var s = r.GetString(i);
            return string.IsNullOrEmpty(s) ? null : DbDate.ParseDate(s);
        }
        int? ReadInt(string col)
        {
            var i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? null : r.GetInt32(i);
        }

        return new RecurringBill
        {
            Id = r.GetInt64(r.GetOrdinal("Id")),
            LedgerId = r.GetInt64(r.GetOrdinal("LedgerId")),
            Type = (TxType)r.GetInt64(r.GetOrdinal("Type")),
            Kind = r.GetInt32(r.GetOrdinal("Kind")),
            RepeatMode = (RepeatMode)r.GetInt64(r.GetOrdinal("RepeatMode")),
            Interval = r.GetInt32(r.GetOrdinal("Interval")),
            IntervalUnit = (RepeatUnit)r.GetInt64(r.GetOrdinal("IntervalUnit")),
            EndMode = (RecurringEndMode)r.GetInt64(r.GetOrdinal("EndMode")),
            EndDate = ReadDate("EndDate"),
            EndCount = ReadInt("EndCount"),
            StartDate = DbDate.ParseDate(r.GetString(r.GetOrdinal("StartDate"))),
            BillTimeMode = (BillTimeMode)r.GetInt64(r.GetOrdinal("BillTimeMode")),
            FixedHour = r.GetInt32(r.GetOrdinal("FixedHour")),
            FixedMinute = r.GetInt32(r.GetOrdinal("FixedMinute")),
            CategoryId = r.GetInt64(r.GetOrdinal("CategoryId")),
            AccountId = r.GetInt64(r.GetOrdinal("AccountId")),
            ToAccountId = r.GetInt64(r.GetOrdinal("ToAccountId")),
            Amount = r.GetInt64(r.GetOrdinal("Amount")),
            Note = r.GetStringOrEmpty("Note"),
            TagIds = r.GetStringOrEmpty("TagIds"),
            IsReimbursable = r.GetInt64(r.GetOrdinal("IsReimbursable")) == 1,
            ExcludeFromIncome = r.GetInt64(r.GetOrdinal("ExcludeFromIncome")) == 1,
            ExcludeFromBudget = r.GetInt64(r.GetOrdinal("ExcludeFromBudget")) == 1,
            Enabled = r.GetInt64(r.GetOrdinal("Enabled")) == 1,
            LastRunDate = ReadDate("LastRunDate"),
            GeneratedCount = r.GetInt32(r.GetOrdinal("GeneratedCount")),
            CreatedAt = DbDate.ParseTime(r.GetStringOrEmpty("CreatedAt")),
            UpdatedAt = DbDate.ParseTime(r.GetStringOrEmpty("UpdatedAt")),
        };
    }
}
