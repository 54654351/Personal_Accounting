namespace Personal_Accounting.Services;

/// <summary>
/// 首屏加载完成后执行一次的后台工作：初始化数据库、补生成到期周期账单。
/// 无论调用多少次都只跑一次，异常写入诊断日志，不影响界面启动。
/// </summary>
public sealed class StartupWorkService
{
    private readonly AppDatabase _db;
    private readonly RecurringBillService _bills;
    private readonly object _sync = new();
    private Task? _task;

    public StartupWorkService(AppDatabase db, RecurringBillService bills)
    {
        _db = db;
        _bills = bills;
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
            });
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("启动后台任务失败。", ex);
        }
    }
}
