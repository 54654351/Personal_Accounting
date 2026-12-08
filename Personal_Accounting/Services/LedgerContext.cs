using Personal_Accounting.Data;
using Personal_Accounting.Models;

namespace Personal_Accounting.Services;

/// <summary>当前账本上下文（多账本）</summary>
public class LedgerContext
{
    private readonly AppDatabase _db;
    private readonly LedgerRepository _ledgers;
    private readonly AppSettings _settings;

    public LedgerContext(AppDatabase db, LedgerRepository ledgers, AppSettings settings)
    {
        _db = db;
        _ledgers = ledgers;
        _settings = settings;
    }

    public async Task<long> GetCurrentLedgerIdAsync()
    {
        await _db.EnsureInitializedAsync();
        var id = _settings.CurrentLedgerId;
        if (id > 0) return id;

        var all = await _ledgers.GetAllAsync();
        id = all.FirstOrDefault(x => x.IsDefault)?.Id ?? all.FirstOrDefault()?.Id ?? 0;
        _settings.CurrentLedgerId = id;
        return id;
    }

    public async Task<Ledger?> GetCurrentAsync()
    {
        var id = await GetCurrentLedgerIdAsync();
        var all = await _ledgers.GetAllAsync();
        return all.FirstOrDefault(x => x.Id == id);
    }

    public async Task SwitchAsync(long ledgerId)
    {
        _settings.CurrentLedgerId = ledgerId;
        await Task.CompletedTask;
    }

    /// <summary>确保当前账本仍然存在，返回有效 id</summary>
    public async Task<long> EnsureValidAsync()
    {
        await _db.EnsureInitializedAsync();
        var all = await _ledgers.GetAllAsync();
        if (all.Count == 0)
        {
            var newId = await _ledgers.AddAsync("日常账本");
            _settings.CurrentLedgerId = newId;
            return newId;
        }

        var current = _settings.CurrentLedgerId;
        if (all.All(x => x.Id != current))
        {
            current = all[0].Id;
            _settings.CurrentLedgerId = current;
        }
        return current;
    }
}
