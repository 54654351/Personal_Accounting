using System.Diagnostics;

namespace Personal_Accounting.Services;

/// <summary>
/// 冷启动分段计时（仅 DEBUG 生效）。
/// 启动关键路径只把打点存内存，首屏 Loaded 后由 Flush 一次性后台刷盘，
/// 避免逐次 File.AppendAllText / logcat 写入干扰启动耗时。
/// Release 构建中 Mark / Flush 的调用点会被编译器移除，不产生任何开销。
/// 真机读取：adb shell run-as com.sherry.accounting cat files/crash.log
/// </summary>
public static class StartupTrace
{
    private static readonly object Sync = new();
    private static readonly List<string> Buffer = new();
    private static long _first;
    private static long _last;
    private static bool _started;
    private static bool _flushed;
#if ANDROID
    private static long _processStart = -2;
#endif

    /// <summary>记录一个阶段点：与上一阶段的间隔、距首次打点的总时长、距 Android 进程启动的时长。</summary>
    [Conditional("DEBUG")]
    public static void Mark(string stage)
    {
        var now = Environment.TickCount64;
        string line;
        bool writeDirectly;
        lock (Sync)
        {
            long delta, total;
            if (!_started)
            {
                _started = true;
                _first = _last = now;
                delta = total = 0;
            }
            else
            {
                delta = now - _last;
                total = now - _first;
                _last = now;
            }
            line = $"[startup] {stage,-32} +{delta,5}ms  T+{total,5}ms  proc+{SinceProcessStart(),5}ms";
            writeDirectly = _flushed;
            if (!writeDirectly) Buffer.Add(line);
        }
        if (writeDirectly) Write(line);
    }

    /// <summary>首屏稳定后一次性把缓冲打点刷到 crash.log / logcat（后台线程，不占首帧）。</summary>
    [Conditional("DEBUG")]
    public static void Flush()
    {
        string[] lines;
        lock (Sync)
        {
            if (_flushed) return;
            _flushed = true;
            lines = Buffer.ToArray();
            Buffer.Clear();
        }
        _ = Task.Run(() =>
        {
            foreach (var l in lines) Write(l);
        });
    }

    private static void Write(string line)
    {
        AppDiagnostics.Log(line);
        Console.WriteLine(line);
    }

    /// <summary>Android 上返回距进程启动的毫秒数，其它平台返回 -1；进程起点只取一次。</summary>
    private static long SinceProcessStart()
    {
#if ANDROID
        try
        {
            if (_processStart == -2)
                _processStart = Android.OS.Process.StartElapsedRealtime;
            return Android.OS.SystemClock.ElapsedRealtime() - _processStart;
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
