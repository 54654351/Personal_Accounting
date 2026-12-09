using System.Diagnostics;

namespace Personal_Accounting.Services;

/// <summary>
/// 临时性能探针：记录「点击 → 目标页首帧」的各阶段耗时，写入 crash.log 便于真机排查。
/// 仅在 DEBUG 下输出，发布版本不产生任何日志开销。
/// </summary>
public static class PerfTrace
{
    private static long _tapAt;

    public static void Tap() => _tapAt = Environment.TickCount64;

    /// <summary>距离最近一次点击的毫秒数（无点击记录时为 -1）</summary>
    public static long SinceTap => _tapAt == 0 ? -1 : Environment.TickCount64 - _tapAt;

    [Conditional("DEBUG")]
    public static void Log(string message) =>
        AppDiagnostics.Log($"[perf] {message} sinceTap={SinceTap}ms");
}
