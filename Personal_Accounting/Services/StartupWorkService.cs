using Personal_Accounting.Data;

namespace Personal_Accounting.Services;

/// <summary>
/// 首屏加载完成后执行一次的后台工作：初始化数据库、补生成到期周期账单。
/// 无论调用多少次都只跑一次，异常写入诊断日志，不影响界面启动。
/// </summary>
public sealed class StartupWorkService
{
    private readonly AppDatabase _db;
    private readonly RecurringBillService _bills;
    private readonly BudgetRepository _budgets;
    private readonly LedgerContext _ledger;
    private readonly AppSettings _settings;
    private readonly BackupService _backup;
    private readonly object _sync = new();
    private Task? _task;

    public StartupWorkService(AppDatabase db, RecurringBillService bills,
        BudgetRepository budgets, LedgerContext ledger, AppSettings settings, BackupService backup)
    {
        _db = db;
        _bills = bills;
        _budgets = budgets;
        _ledger = ledger;
        _settings = settings;
        _backup = backup;
    }

    public Task RunOnceAsync()
    {
        lock (_sync)
            return _task ??= RunCoreAsync();
    }

    private async Task RunCoreAsync()
    {
        try
        {
            await Task.Run(async () =>
            {
                await _db.EnsureInitializedAsync();
                var created = await _bills.GenerateDueAsync();
                if (created > 0)
                    AppDiagnostics.Log($"启动时补生成周期账单 {created} 条。");

                // 「更多设置 → 自动预算」：本月已设预算、下月还没设时，按本月金额顺延生成
                if (_settings.AutoBudget)
                    await EnsureNextMonthBudgetAsync();

                // 到期的按日期定时备份（失败只写日志，不影响启动）
                await _backup.RunScheduledBackupIfDueAsync();
            });
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("启动后台任务失败。", ex);
        }
    }

    private async Task EnsureNextMonthBudgetAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        var today = DateTime.Today;
        var current = await _budgets.GetAsync(ledgerId, today.Year, today.Month);
        if (current <= 0) return;

        var next = today.AddMonths(1);
        if (await _budgets.GetAsync(ledgerId, next.Year, next.Month) > 0) return;

        await _budgets.SetAsync(ledgerId, next.Year, next.Month, current);
        AppDiagnostics.Log($"按本月预算自动生成 {next.Year}年{next.Month}月预算：{current}。");
    }
}
