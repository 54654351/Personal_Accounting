namespace Personal_Accounting.Services;

/// <summary>
/// 轻量诊断日志：写入应用数据目录下的 crash.log，供用户导出或在开发时排查。
/// 所有写入都吞掉异常，日志失败绝不影响主流程。
/// </summary>
public static class AppDiagnostics
{
    public const string LogFileName = "crash.log";

    public static string LogPath
    {
        get
        {
            try
            {
                return Path.Combine(FileSystem.Current.AppDataDirectory, LogFileName);
            }
            catch
            {
                return Path.Combine(Path.GetTempPath(), LogFileName);
            }
        }
    }

    public static void Log(string message, Exception? ex = null)
    {
        try
        {
            var text = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
            if (ex != null) text += $"\n{ex}";
            File.AppendAllText(LogPath, text + "\n\n");
        }
        catch
        {
            // 忽略日志写入失败
        }
    }

    /// <summary>读取最近的日志内容（最多返回末尾 maxChars 个字符）</summary>
    public static string ReadLog(int maxChars = 20000)
    {
        try
        {
            var path = LogPath;
            if (!File.Exists(path)) return "";
            var text = File.ReadAllText(path);
            return text.Length <= maxChars ? text : text[^maxChars..];
        }
        catch
        {
            return "";
        }
    }
}
