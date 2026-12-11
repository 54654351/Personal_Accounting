using System.Windows.Input;
using Microsoft.Data.Sqlite;
using Personal_Accounting.Data;

namespace Personal_Accounting.Services;

public class BackupFileInfo
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime Created { get; set; }
    public string SizeText => SizeBytes switch
    {
        < 1024 => $"{SizeBytes} B",
        < 1024 * 1024 => $"{SizeBytes / 1024.0:0.#} KB",
        _ => $"{SizeBytes / 1024.0 / 1024.0:0.##} MB",
    };
    public string DateText => Created.ToString("yyyy-MM-dd HH:mm");

    /// <summary>由页面模型注入，让列表项可直接绑定命令，避免跨层 Source 绑定。</summary>
    public ICommand? ShareCommand { get; set; }
    public ICommand? DeleteCommand { get; set; }
}

/// <summary>本地数据库备份与恢复</summary>
public class BackupService
{
    /// <summary>自动备份最小间隔，避免频繁切前后台时重复备份。</summary>
    private static readonly TimeSpan AutoBackupInterval = TimeSpan.FromMinutes(10);
    /// <summary>自动备份最多保留的份数。</summary>
    private const int AutoBackupKeep = 10;

    private readonly AppDatabase _db;
    private readonly AppSettings _settings;

    public BackupService(AppDatabase db, AppSettings settings)
    {
        _db = db;
        _settings = settings;
    }

    /// <summary>
    /// 默认备份目录。
    /// Android 使用「应用专属外部目录」，路径形如
    /// /storage/emulated/0/Android/data/com.sherry.accounting/files/backups，
    /// 文件管理器 / USB 可以找到；旧版本用的私有目录 /data/user/0/... 普通用户无法访问。
    /// </summary>
    public static string GetDefaultDirectory()
    {
#if ANDROID
        var external = Android.App.Application.Context.GetExternalFilesDir(null)?.AbsolutePath;
        if (!string.IsNullOrWhiteSpace(external))
            return Path.Combine(external, "backups");
#endif
        return Path.Combine(FileSystem.Current.AppDataDirectory, "backups");
    }

    /// <summary>旧版本默认目录（应用私有目录），仅用于把历史备份继续列出来。</summary>
    private static string LegacyDirectory => Path.Combine(FileSystem.Current.AppDataDirectory, "backups");

    public string GetBackupDirectory()
    {
        var custom = _settings.BackupPath?.Trim();
        if (!string.IsNullOrWhiteSpace(custom) && Path.IsPathRooted(custom))
        {
            try
            {
                if (!Directory.Exists(custom)) Directory.CreateDirectory(custom);
                return custom;
            }
            catch (Exception ex)
            {
                AppDiagnostics.Log($"自定义备份路径不可用，已回退默认路径：{custom}", ex);
            }
        }

        var dir = GetDefaultDirectory();
        try
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log($"创建默认备份目录失败：{dir}", ex);
        }
        return dir;
    }

    /// <summary>执行一次备份；auto=true 时使用自动备份前缀，便于按份数轮转。</summary>
    public async Task<string> BackupAsync(bool auto = false)
    {
        var dir = GetBackupDirectory();
        var prefix = auto ? "sherry_backup_auto_" : "sherry_backup_";
        var fileName = $"{prefix}{DateTime.Now:yyyyMMdd_HHmmss}.db";
        var destPath = Path.Combine(dir, fileName);

        await using var src = await _db.OpenAsync();
        await src.ExecuteAsync("PRAGMA wal_checkpoint(TRUNCATE);");

        await using var dest = new SqliteConnection($"Data Source={destPath}");
        await dest.OpenAsync();
        src.BackupDatabase(dest);

        return fileName;
    }

    /// <summary>
    /// 离开应用时触发的自动备份。开关关闭或距上次不足 10 分钟时跳过；
    /// 失败只写日志，不影响应用退到后台。
    /// </summary>
    public async Task<string?> AutoBackupAsync()
    {
        if (!_settings.LocalAutoBackup) return null;
        if (DateTime.Now - _settings.LastAutoBackupAt < AutoBackupInterval) return null;

        try
        {
            await _db.EnsureInitializedAsync();
            var name = await BackupAsync(auto: true);
            _settings.LastAutoBackupAt = DateTime.Now;
            TrimAutoBackups();
            AppDiagnostics.Log($"自动备份完成：{name}");
            return name;
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("自动备份失败。", ex);
            return null;
        }
    }

    /// <summary>自动备份只保留最近 N 份，手动备份不受影响。</summary>
    private void TrimAutoBackups()
    {
        try
        {
            var dir = GetBackupDirectory();
            var files = Directory.GetFiles(dir, "sherry_backup_auto_*.db")
                .Select(p => new FileInfo(p))
                .OrderByDescending(f => f.LastWriteTime)
                .Skip(AutoBackupKeep)
                .ToList();
            foreach (var f in files) f.Delete();
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("清理旧自动备份失败。", ex);
        }
    }

    public List<BackupFileInfo> ListBackups()
    {
        var dirs = new[] { GetBackupDirectory(), LegacyDirectory }
            .Where(Directory.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return dirs
            .SelectMany(dir => Directory.GetFiles(dir, "sherry_backup_*.db"))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(p => new BackupFileInfo
            {
                Name = System.IO.Path.GetFileName(p),
                Path = p,
                SizeBytes = new FileInfo(p).Length,
                Created = ParseBackupTime(p),
            })
            .OrderByDescending(x => x.Created)
            .ToList();
    }

    /// <summary>优先按文件名中的时间戳排序；旧文件回退到创建时间。</summary>
    private static DateTime ParseBackupTime(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (name.Length >= 15 && DateTime.TryParseExact(name[^15..], "yyyyMMdd_HHmmss",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var parsed))
            return parsed;
        return File.GetCreationTime(path);
    }

    public async Task RestoreAsync(string backupPath)
    {
        if (!File.Exists(backupPath)) throw new FileNotFoundException("备份文件不存在", backupPath);
        await _db.RestoreFromFileAsync(backupPath, GetBackupDirectory());
    }

    public void DeleteBackup(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    /// <summary>清空本地账单数据（保留分类、账户、账本等基础数据）</summary>
    public async Task ClearAllTransactionsAsync()
    {
        await _db.EnsureInitializedAsync();
        await using var conn = await _db.OpenAsync();
        using var tx = conn.BeginTransaction();
        await conn.ExecuteAsync(tx, "DELETE FROM TxTag");
        await conn.ExecuteAsync(tx, "DELETE FROM TxRecord");
        await conn.ExecuteAsync(tx, "UPDATE Account SET Balance=0, Principal=0, SettledAmount=0");
        await tx.CommitAsync();
    }

    public async Task ShareAsync(string path)
    {
        await BillTransferActions.ShareAsync(System.IO.Path.GetFileName(path), path, "分享备份文件");
    }
}
