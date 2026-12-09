using System.Diagnostics;

namespace Personal_Accounting.Services;

/// <summary>
/// 冷启动分段计时（仅 DEBUG 生效）。
/// 记录从进程启动到首屏数据就绪的各阶段耗时，写入 crash.log 并输出到 stdout（logcat 可见）。
/// Release 构建中 Mark 的调用点会被编译器移除，不产生任何开销。
/// 真机读取：adb shell run-as com.sherry.accounting cat files/crash.log
/// </summary>
public static class StartupTrace
{
    private static readonly object Sync = new();
    private static long _first;
    private static long _last;
    private static bool _started;

    /// <summary>
    /// 记录一个阶段点：与上一阶段的间隔、距首次打点的总时长、距 Android 进程启动的时长。
    /// proc+ 包含 .NET 运行时 / 程序集加载 / MainActivity 创建等原生阶段，可与 am start -W 的 WaitTime 对照。
    /// </summary>
    [Conditional("DEBUG")]
    public static void Mark(string stage)
    {
        var now = Environment.TickCount64;
        long delta, total;
        lock (Sync)
        {
            if (!_started)
            {
                _started = true;
                _first = _last = now;
                delta = 0;
                total = 0;
            }
            else
            {
                delta = now - _last;
                total = now - _first;
                _last = now;
            }
        }

        var line = $"[startup] {stage,-32} +{delta,5}ms  T+{total,5}ms  proc+{SinceProcessStart(),5}ms";
        AppDiagnostics.Log(line);
        Console.WriteLine(line);
    }

    /// <summary>Android 上返回距进程启动的毫秒数，其它平台返回 -1。</summary>
    private static long SinceProcessStart()
    {
#if ANDROID
        try
        {
            return Android.OS.SystemClock.ElapsedRealtime() - Android.OS.Process.StartElapsedRealtime;
        }
        catch
        {
            return -1;
        }
#else
        return -1;
#endif
    }
}
