namespace Personal_Accounting.Data;

public class BudgetRepository
{
    private readonly AppDatabase _db;

    public BudgetRepository(AppDatabase db) => _db = db;

    public async Task<long> GetAsync(long ledgerId, int year, int month)
    {
        await using var conn = await _db.OpenAsync();
        return await conn.ScalarLongAsync(
            "SELECT Amount FROM Budget WHERE LedgerId=@l AND Year=@y AND Month=@m LIMIT 1",
            ("@l", ledgerId), ("@y", year), ("@m", month));
    }

    public async Task SetAsync(long ledgerId, int year, int month, long amount)
    {
        await using var conn = await _db.OpenAsync();
        await conn.ExecuteAsync("""
            INSERT INTO Budget(LedgerId, Year, Month, Amount) VALUES(@l, @y, @m, @a)
            ON CONFLICT(LedgerId, Year, Month) DO UPDATE SET Amount=excluded.Amount
            """, ("@l", ledgerId), ("@y", year), ("@m", month), ("@a", amount));
    }
}
