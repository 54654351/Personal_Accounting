using System.Windows.Input;
using Microsoft.Data.Sqlite;
using Personal_Accounting.Data;

namespace Personal_Accounting.Services;

public class BackupFileInfo
{
    public string Name { get; set; } = "";
    /// <summary>物理路径或 Android content:// 文档 Uri，统一作为备份定位符。</summary>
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

/// <summary>备份目录中的一个文件（定位符可能是物理路径或 content Uri）。</summary>
public sealed record BackupEntry(string Name, string Locator, long SizeBytes, DateTime Modified);

/// <summary>不同存储位置（普通目录 / Android SAF 授权目录）的统一抽象。</summary>
public interface IBackupStore
{
    string DisplayPath { get; }
    Task<string> CommitAsync(string tempFile, string fileName);
    Task<Stream> OpenReadAsync(string locator);
    Task DeleteAsync(string locator);
    Task<IReadOnlyList<BackupEntry>> ListAsync();
}

/// <summary>不需要平台授权的普通文件目录。</summary>
internal sealed class PhysicalBackupStore : IBackupStore
{
    private readonly string _dir;
    public PhysicalBackupStore(string dir) => _dir = dir;
    public string DisplayPath => _dir;

    public Task<string> CommitAsync(string tempFile, string fileName)
    {
        Directory.CreateDirectory(_dir);
        var dest = System.IO.Path.Combine(_dir, fileName);
        File.Copy(tempFile, dest, overwrite: true);
        return Task.FromResult(dest);
    }

    public Task<Stream> OpenReadAsync(string locator) =>
        Task.FromResult<Stream>(File.OpenRead(locator));

    public Task DeleteAsync(string locator)
    {
        if (File.Exists(locator)) File.Delete(locator);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<BackupEntry>> ListAsync()
    {
        if (!Directory.Exists(_dir))
            return Task.FromResult<IReadOnlyList<BackupEntry>>(Array.Empty<BackupEntry>());

        IReadOnlyList<BackupEntry> result = Directory.GetFiles(_dir, "sherry_backup_*")
            .Where(p => p.EndsWith(".db", StringComparison.OrdinalIgnoreCase) ||
                        p.EndsWith(".db.enc", StringComparison.OrdinalIgnoreCase))
            .Select(p =>
            {
                var fi = new FileInfo(p);
                return new BackupEntry(fi.Name, p, fi.Length, fi.LastWriteTime);
            })
            .ToList();
        return Task.FromResult(result);
    }
}

/// <summary>本地数据库备份与恢复</summary>
public class BackupService
{
    /// <summary>切后台自动备份最小间隔，避免频繁切前后台时重复备份。</summary>
    private static readonly TimeSpan AutoBackupInterval = TimeSpan.FromMinutes(10);
    private const int AutoBackupKeep = 10;

    private readonly AppDatabase _db;
    private readonly AppSettings _settings;
    private readonly SemaphoreSlim _gate = new(1, 1);
    /// <summary>串行化定时任务的“检查到期 → 备份 → 写入上次执行时间”，防止启动与切后台并发重复备份。</summary>
    private readonly SemaphoreSlim _scheduleGate = new(1, 1);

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
            return System.IO.Path.Combine(external, "backups");
#endif
        return System.IO.Path.Combine(FileSystem.Current.AppDataDirectory, "backups");
    }

    /// <summary>旧版本默认目录（应用私有目录），仅用于把历史备份继续列出来。</summary>
    private static string LegacyDirectory => System.IO.Path.Combine(FileSystem.Current.AppDataDirectory, "backups");

    /// <summary>当前备份位置的可展示路径（SAF 目录会转换成尽量可读的形式）。</summary>
    public string GetBackupDirectory()
    {
#if ANDROID
        if (!string.IsNullOrWhiteSpace(_settings.BackupTreeUri))
            return string.IsNullOrWhiteSpace(_settings.BackupPath)
                ? "已授权的文件夹"
                : _settings.BackupPath;
#endif
        var custom = _settings.BackupPath?.Trim();
        if (!string.IsNullOrWhiteSpace(custom) && System.IO.Path.IsPathRooted(custom))
            return custom;
        return GetDefaultDirectory();
    }

    /// <summary>普通文件目录；SAF 目录取代它作为当前写入位置。</summary>
    private PhysicalBackupStore GetPhysicalStore()
    {
        var custom = _settings.BackupPath?.Trim();
        if (!string.IsNullOrWhiteSpace(custom) && System.IO.Path.IsPathRooted(custom))
        {
            try
            {
                if (!Directory.Exists(custom)) Directory.CreateDirectory(custom);
                return new PhysicalBackupStore(custom);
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
        return new PhysicalBackupStore(dir);
    }

    private IBackupStore CurrentStore
    {
        get
        {
#if ANDROID
            if (!string.IsNullOrWhiteSpace(_settings.BackupTreeUri))
                return new SafBackupStore(_settings.BackupTreeUri);
#endif
            return GetPhysicalStore();
        }
    }

    /// <summary>恢复默认目录：清除自定义路径与 SAF 授权标记（系统授权本身保留在系统设置中，不影响）。</summary>
    public void ResetBackupFolder()
    {
        _settings.BackupPath = "";
        _settings.BackupTreeUri = "";
    }

    /// <summary>执行一次手动备份，返回文件名。</summary>
    public Task<string> BackupAsync(bool auto = false) =>
        BackupWithPrefixAsync(auto ? "sherry_backup_auto_" : "sherry_backup_");

    private async Task<string> BackupWithPrefixAsync(string prefix)
    {
        await _gate.WaitAsync();
        try
        {
            return await BackupCoreAsync(prefix);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string> BackupCoreAsync(string prefix)
    {
        var tempFile = await CreateDatabaseCopyAsync();
        string? encryptedFile = null;
        try
        {
            var upload = tempFile;
            var password = await FileEncryptionService.GetPasswordAsync();
            if (!string.IsNullOrEmpty(password))
            {
                upload = tempFile + FileEncryptionService.Suffix;
                await FileEncryptionService.EncryptFileAsync(tempFile, upload, password);
                encryptedFile = upload;
            }

            var fileName = $"{prefix}{DateTime.Now:yyyyMMdd_HHmmss}.db" + (encryptedFile == null ? "" : FileEncryptionService.Suffix);
            var store = CurrentStore;
            await store.CommitAsync(upload, fileName);
            AppDiagnostics.Log($"备份完成：{fileName} → {store.DisplayPath}");
            return fileName;
        }
        finally
        {
            TryDelete(tempFile);
            if (encryptedFile != null) TryDelete(encryptedFile);
        }
    }

    /// <summary>把当前 SQLite 一致性备份复制到缓存临时文件（WAL 已合并）。</summary>
    private async Task<string> CreateDatabaseCopyAsync()
    {
        await _db.EnsureInitializedAsync();
        var tmpDir = System.IO.Path.Combine(FileSystem.CacheDirectory, "backup-tmp");
        Directory.CreateDirectory(tmpDir);
        var tempFile = System.IO.Path.Combine(tmpDir, $"copy_{Guid.NewGuid():N}.db");

        await using var src = await _db.OpenAsync();
        await src.ExecuteAsync("PRAGMA wal_checkpoint(TRUNCATE);");

        await using var dest = new SqliteConnection($"Data Source={tempFile}");
        await dest.OpenAsync();
        src.BackupDatabase(dest);
        return tempFile;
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
            var name = await BackupWithPrefixAsync("sherry_backup_auto_");
            _settings.LastAutoBackupAt = DateTime.Now;
            await TrimAsync("sherry_backup_auto_", AutoBackupKeep);
            return name;
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("自动备份失败。", ex);
            return null;
        }
    }

    /// <summary>按日期频率执行定时备份；到期才真正生成文件。</summary>
    public async Task<string?> RunScheduledBackupIfDueAsync()
    {
        await _scheduleGate.WaitAsync();
        try
        {
            var mode = _settings.ScheduleBackupMode;
            if (mode is "off" or "") return null;
            var now = DateTime.Now;
            if (!BackupSchedule.IsDue(
                    mode,
                    _settings.LastScheduleBackupAt,
                    now,
                    _settings.ScheduleBackupWeekDay,
                    _settings.ScheduleBackupMonthDay,
                    _settings.ScheduleBackupYearMonth,
                    _settings.ScheduleBackupYearDay)) return null;

            try
            {
                var name = await BackupWithPrefixAsync("sherry_backup_schedule_");
                _settings.LastScheduleBackupAt = DateTime.Now;
                await TrimAsync("sherry_backup_schedule_", _settings.ScheduleBackupKeep);
                AppDiagnostics.Log($"定时备份完成：{name}（{mode}）");
                return name;
            }
            catch (Exception ex)
            {
                AppDiagnostics.Log("定时备份失败。", ex);
                return null;
            }
        }
        finally
        {
            _scheduleGate.Release();
        }
    }

    /// <summary>启动 / 离开应用时统一调用：先补到期的定时备份，再做离开自动备份。</summary>
    public async Task RunBackgroundBackupAsync()
    {
        await RunScheduledBackupIfDueAsync();
        await AutoBackupAsync();
    }

    /// <summary>按保留份数删除当前目录中最旧的同类备份；keep&lt;=0 表示不自动清理。</summary>
    private async Task TrimAsync(string prefix, int keep)
    {
        if (keep <= 0) return;
        try
        {
            var store = CurrentStore;
            var files = (await store.ListAsync())
                .Where(e => e.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => ParseBackupTime(e.Name, e.Modified))
                .Skip(keep)
                .ToList();
            foreach (var f in files)
                await store.DeleteAsync(f.Locator);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("清理旧备份失败。", ex);
        }
    }

    public async Task<List<BackupFileInfo>> ListBackupsAsync()
    {
        var result = new Dictionary<string, BackupFileInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            AddEntriesAsync(await CurrentStore.ListAsync());
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("读取当前备份目录失败，尝试列出历史私有目录。", ex);
        }

        // 旧版本私有目录中的历史备份继续可见。
        try
        {
            if (Directory.Exists(LegacyDirectory))
                AddEntriesAsync(await new PhysicalBackupStore(LegacyDirectory).ListAsync());
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("读取历史备份目录失败。", ex);
        }

        return result.Values.OrderByDescending(x => x.Created).ToList();

        void AddEntriesAsync(IEnumerable<BackupEntry> entries)
        {
            foreach (var e in entries)
            {
                var info = new BackupFileInfo
                {
                    Name = e.Name,
                    Path = e.Locator,
                    SizeBytes = e.SizeBytes,
                    Created = ParseBackupTime(e.Name, e.Modified),
                };
                result[e.Locator] = info;
            }
        }
    }

    /// <summary>优先按文件名中的时间戳排序；旧文件回退到修改时间。</summary>
    private static DateTime ParseBackupTime(string fileName, DateTime fallback)
    {
        var name = System.IO.Path.GetFileNameWithoutExtension(fileName);
        if (name.Length >= 15 && DateTime.TryParseExact(name[^15..], "yyyyMMdd_HHmmss",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var parsed))
            return parsed;
        return fallback;
    }

    public async Task RestoreAsync(string backupLocator)
    {
        await _gate.WaitAsync();
        try
        {
            // 先把 SAF Uri / 外部文件复制到缓存，并完成恢复前安全备份；任何一步失败都不动现有库。
            var materialized = await MaterializeAsync(backupLocator, "restore.bin");
            var source = materialized;
            try
            {
                source = await DecryptIfNeededAsync(materialized)
                         ?? throw new InvalidDataException("备份文件已加密，密码错误或未输入密码，无法恢复。");

                var safety = await BackupCoreAsync("sherry_backup_before_restore_");
                AppDiagnostics.Log($"恢复前安全备份：{safety}");
                await _db.RestoreFromFileAsync(source, createSafetyBackup: false);
            }
            finally
            {
                TryDelete(materialized);
                if (!string.Equals(source, materialized, StringComparison.OrdinalIgnoreCase)) TryDelete(source);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>备份文件是加密容器时先解密到临时文件；未加密原样返回；密码错误返回 null。</summary>
    private async Task<string?> DecryptIfNeededAsync(string path)
    {
        if (!FileEncryptionService.IsEncryptedFile(path)) return path;

        var password = await FileEncryptionService.GetPasswordAsync();
        if (!string.IsNullOrEmpty(password))
        {
            var plain = FileEncryptionService.TryDecryptFile(path, password!);
            if (plain != null) return plain;
        }

        // 已保存的密码解不开（例如换了密码）：让用户手动输入一次。
        var input = await PromptPasswordAsync();
        return string.IsNullOrEmpty(input) ? null : FileEncryptionService.TryDecryptFile(path, input);
    }

    /// <summary>恢复加密备份时请求密码；界面不可用时返回 null。</summary>
    private static async Task<string?> PromptPasswordAsync()
    {
        try
        {
            var shell = Shell.Current;
            if (shell == null) return null;
            return await shell.DisplayPromptAsync("备份已加密", "请输入文件加密密码。", "解密", "取消", "请输入密码", 32);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("请求备份解密密码失败。", ex);
            return null;
        }
    }

    public Task DeleteBackupAsync(string locator)
    {
#if ANDROID
        if (SafBackupStore.IsSafUri(locator))
            return new SafBackupStore(_settings.BackupTreeUri).DeleteAsync(locator);
#endif
        if (File.Exists(locator)) File.Delete(locator);
        return Task.CompletedTask;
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

    /// <summary>把备份（含 SAF Uri）复制到缓存后调用系统分享。</summary>
    public async Task ShareAsync(string locator, string? fileName = null)
    {
        var displayName = string.IsNullOrWhiteSpace(fileName)
            ? (locator.StartsWith("content:", StringComparison.OrdinalIgnoreCase)
                ? $"backup_{DateTime.Now:yyyyMMdd_HHmmss}.db"
                : System.IO.Path.GetFileName(locator))
            : fileName;

        var temp = await MaterializeAsync(locator, displayName);
        // 分享是异步拉起系统面板，不立即删除缓存文件，避免面板读取时文件已不存在。
        await BillTransferActions.ShareAsync(displayName, temp, "分享备份文件");
    }

    /// <summary>把定位符对应的文件读到缓存，返回缓存物理路径。</summary>
    private async Task<string> MaterializeAsync(string locator, string fileName)
    {
        var tmpDir = System.IO.Path.Combine(FileSystem.CacheDirectory, "backup-open");
        Directory.CreateDirectory(tmpDir);
        var safeName = string.Concat(fileName.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var target = System.IO.Path.Combine(tmpDir, $"{Guid.NewGuid():N}_{safeName}");

        await using var input = await OpenReadAsync(locator);
        await using var output = File.Create(target);
        await input.CopyToAsync(output);
        return target;
    }

    private Task<Stream> OpenReadAsync(string locator)
    {
#if ANDROID
        if (SafBackupStore.IsSafUri(locator))
            return new SafBackupStore(_settings.BackupTreeUri).OpenReadAsync(locator);
#endif
        if (!File.Exists(locator)) throw new FileNotFoundException("备份文件不存在", locator);
        return Task.FromResult<Stream>(new FileStream(locator, FileMode.Open, FileAccess.Read, FileShare.Read));
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // 临时文件清理失败不影响备份结果。
        }
    }
}
