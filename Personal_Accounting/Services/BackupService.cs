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
    private readonly AppDatabase _db;
    private readonly AppSettings _settings;

    public BackupService(AppDatabase db, AppSettings settings)
    {
        _db = db;
        _settings = settings;
    }

    public string GetBackupDirectory()
    {
        var dir = string.IsNullOrWhiteSpace(_settings.BackupPath)
            ? Path.Combine(FileSystem.Current.AppDataDirectory, "backups")
            : _settings.BackupPath;
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        return dir;
    }

    public async Task<string> BackupAsync()
    {
        var dir = GetBackupDirectory();
        var fileName = $"sherry_backup_{DateTime.Now:yyyyMMdd_HHmmss}.db";
        var destPath = Path.Combine(dir, fileName);

        await using var src = await _db.OpenAsync();
        await src.ExecuteAsync("PRAGMA wal_checkpoint(TRUNCATE);");

        await using var dest = new SqliteConnection($"Data Source={destPath}");
        await dest.OpenAsync();
        src.BackupDatabase(dest);

        return fileName;
    }

    public List<BackupFileInfo> ListBackups()
    {
        var dir = GetBackupDirectory();
        if (!Directory.Exists(dir)) return new List<BackupFileInfo>();
        return Directory.GetFiles(dir, "sherry_backup_*.db")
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
        await _db.RestoreFromFileAsync(backupPath);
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
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "分享备份文件",
            File = new ShareFile(path),
        });
    }
}
