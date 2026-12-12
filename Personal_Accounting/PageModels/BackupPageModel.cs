using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Personal_Accounting.PageModels;

public partial class BackupRow : ObservableObject
{
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    public bool IsToggle { get; set; }
    public bool ShowChevron { get; set; }
    public string Key { get; set; } = "";
    [ObservableProperty] private bool boolValue;
    [ObservableProperty] private string valueText = "";

    /// <summary>由页面模型注入，供列表项直接绑定点击事件。</summary>
    public ICommand? ItemTappedCommand { get; set; }
}

public class BackupGroup
{
    public string Title { get; set; } = "";
    public ObservableCollection<BackupRow> Rows { get; } = new();
}

public partial class BackupPageModel : ObservableObject
{
    private readonly BackupService _backup;
    private readonly AppSettings _s;

    public BackupPageModel(BackupService backup, AppSettings s)
    {
        _backup = backup;
        _s = s;
    }

    public ObservableCollection<BackupGroup> Groups { get; } = new();

    public void Load()
    {
        Groups.Clear();

        Groups.Add(Make("云备份",
            Tap("打开云备份", "尚未开放：当前仅支持本地备份与恢复", "cloud_open", "尚未开放"),
            Tap("重新上传备份", "当云备份数据一直缺失或错误时，此操作可将本地数据重新同步至云端服务器", "cloud_upload", "执行"),
            Tap("重下载备份", "当本地数据一直缺失或错误时，此操作可将云备份数据重新同步至本地", "cloud_download", "执行"),
            Toggle("多设备使用", "使用多台设备同时记账，建议开启此选项", _s.MultiDevice),
            Toggle("附件自动上传", "附件和图片会自动上传至云端备份", _s.AttachmentAutoUpload)));

        Groups.Add(Make("云数据删除",
            Tap("云数据清除", "完全清除服务器端的数据", "cloud_clear", "清除"),
            Tap("本地数据清除", "清除本地数据，但会保留备份文件", "local_clear", "清除"),
            Tap("恢复历史数据", "当你操作错误时，可恢复至历史某一时间点数据", "history_restore", "执行")));

        Groups.Add(Make("本地备份",
            Tap("数据迁移", "将一台设备的数据迁移至另一台设备", "migrate", "分享"),
            Tap("执行本地备份", "将当前数据备份到本地文件夹", "local_backup", "执行"),
            Tap("恢复本地备份", "从备份文件恢复数据", "local_restore", "选择"),
            Tap("备份文件管理", "删除你不在本地备份的数据文件", "file_manage", "管理")));

        Groups.Add(Make("本地自动备份",
            Toggle("离开应用时自动备份一次", "切到后台或返回桌面时备份，最多保留最近 10 份", _s.LocalAutoBackup),
            Tap("按日期自动备份", "按天 / 周 / 月 / 年定期备份，启动和切后台时检查", "schedule_mode",
                BackupSchedule.Display(_s.ScheduleBackupMode)),
            Tap("自动备份保留份数", "超过份数后自动删除最旧的定时备份；0 表示不清理", "schedule_keep",
                _s.ScheduleBackupKeep <= 0 ? "不自动清理" : $"{_s.ScheduleBackupKeep} 份"),
            Tap("备份文件夹", "点此选择系统文件夹；留空恢复默认目录", "backup_path", _backup.GetBackupDirectory()),
            Tap("恢复默认文件夹", null, "backup_path_reset", BackupService.GetDefaultDirectory())));

        Groups.Add(Make("WebDAV备份",
            Tap("网盘备份配置", "将备份文件同步至支持WebDAV的网盘", "webdav_cfg",
                string.IsNullOrWhiteSpace(_s.WebDavConfig) ? "未配置" : "已配置"),
            Tap("执行网盘备份", "将数据文件保存在配置的网盘中", "webdav_backup", "执行"),
            Tap("恢复网盘备份", "从网盘恢复你的数据文件", "webdav_restore", "执行"),
            Tap("备份文件管理", "删除你在网盘中的数据文件", "webdav_manage", "管理"),
            Toggle("网盘自动备份", "尚未开放：WebDAV 同步开发中", _s.WebDavAutoBackup),
            Value("每日自动备份次数", "设置每日自动备份次数，节省流量", "daily_limit")));
    }

    private BackupGroup Make(string title, params BackupRow[] rows)
    {
        var g = new BackupGroup { Title = title };
        foreach (var r in rows)
        {
            r.ItemTappedCommand = ItemTappedCommand;
            g.Rows.Add(r);
        }
        return g;
    }
    private BackupRow Toggle(string title, string? sub, bool val) =>
        new() { Title = title, Subtitle = sub, IsToggle = true, BoolValue = val, Key = title };
    private BackupRow Tap(string title, string? sub, string key, string value = "") =>
        new() { Title = title, Subtitle = sub, IsToggle = false, ShowChevron = true, Key = key, ValueText = value, ItemTappedCommand = ItemTappedCommand };
    private BackupRow Value(string title, string? sub, string key) =>
        new() { Title = title, Subtitle = sub, IsToggle = false, ShowChevron = true, Key = key, ValueText = ValueForKey(key) };

    private string ValueForKey(string key) => key switch
    {
        "daily_limit" => _s.DailyBackupLimit == 0 ? "无限制" : $"{_s.DailyBackupLimit}次",
        _ => "",
    };

    public void SetToggle(BackupRow row)
    {
        switch (row.Key)
        {
            case "多设备使用": _s.MultiDevice = row.BoolValue; break;
            case "附件自动上传": _s.AttachmentAutoUpload = row.BoolValue; break;
            case "在应用正常退出时进行一次数据备份":
            case "离开应用时自动备份一次": _s.LocalAutoBackup = row.BoolValue; break;
            case "网盘自动备份": _s.WebDavAutoBackup = row.BoolValue; break;
        }
    }

    [RelayCommand]
    public async Task ItemTappedAsync(BackupRow? row)
    {
        if (row == null) return;
        try
        {
            switch (row.Key)
            {
                case "cloud_open":
                    row.ValueText = "尚未开放";
                    await Toast("云端备份尚未开放，当前仅支持本地备份与恢复");
                    break;
                case "local_backup":
                    var name = await _backup.BackupAsync();
                    await Toast($"备份成功：{name}");
                    break;
                case "local_restore":
                    await PickAndRestoreAsync();
                    break;
                case "local_clear":
                    var ok = await Shell.Current.DisplayAlert("清除本地数据", "将删除所有账单记录，且不可恢复（备份文件保留）。确定继续？", "清除", "取消");
                    if (!ok) break;
                    var ok2 = await Shell.Current.DisplayAlert("再次确认", "真的要清空全部账单吗？此操作无法撤销。", "清空", "取消");
                    if (!ok2) break;
                    await _backup.ClearAllTransactionsAsync();
                    await Toast("本地数据已清除");
                    break;
                case "backup_path":
                    await PickBackupFolderAsync(row);
                    break;
                case "backup_path_reset":
                    _backup.ResetBackupFolder();
                    await Toast("已恢复默认备份文件夹");
                    Load();
                    break;
                case "schedule_mode":
                    await PickScheduleModeAsync(row);
                    break;
                case "schedule_keep":
                    await PickScheduleKeepAsync(row);
                    break;
                case "migrate":
                    await ShareLatestBackupAsync();
                    break;
                case "file_manage":
                    await Shell.Current.GoToAsync("backupfiles");
                    break;
                case "daily_limit":
                    var c = await Shell.Current.DisplayActionSheet("每日自动备份次数", "取消", null, "无限制", "1次", "2次", "3次");
                    if (c == "无限制") { _s.DailyBackupLimit = 0; row.ValueText = "无限制"; }
                    else if (c != null && c.EndsWith("次") && int.TryParse(c.TrimEnd('次'), out var n)) { _s.DailyBackupLimit = n; row.ValueText = c; }
                    break;
                default:
                    await Toast($"{row.Title}：尚未开放，敬请期待");
                    break;
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("操作失败", ex.Message, "好");
        }
    }

    private async Task PickAndRestoreAsync()
    {
        var result = await FilePicker.Default.PickAsync();
        if (result == null) return;
        var ok = await Shell.Current.DisplayAlert("恢复备份", $"将用「{result.FileName}」覆盖当前数据，确定？建议先执行一次本地备份。", "恢复", "取消");
        if (!ok) return;

        // Android 系统选择器可能返回 content://，此时 FullPath 为空，先复制到应用缓存。
        var locator = result.FullPath;
        if (string.IsNullOrWhiteSpace(locator))
        {
            var dir = Path.Combine(FileSystem.CacheDirectory, "backup-open");
            Directory.CreateDirectory(dir);
            locator = Path.Combine(dir, $"picked_{Guid.NewGuid():N}.db");
            await using var input = await result.OpenReadAsync();
            await using var output = File.Create(locator);
            await input.CopyToAsync(output);
        }

        await _backup.RestoreAsync(locator);
        await Shell.Current.DisplayAlert("已恢复",
            "数据已恢复完成。恢复前已自动生成一份安全备份，可在「备份文件管理」中查看；建议关闭并重新打开应用。", "好");
    }

    private async Task PickBackupFolderAsync(BackupRow row)
    {
        try
        {
            var choice = await BackupFolderPicker.PickAsync();
            if (choice == null) return;

            _s.BackupTreeUri = choice.TreeUri;
            _s.BackupPath = choice.TreeUri.Length == 0 ? choice.DisplayPath : "";
            row.ValueText = choice.DisplayPath;
            await Toast("备份文件夹已更新");
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("选择备份文件夹失败。", ex);
            await UiFeedback.AlertAsync(Shell.Current?.CurrentPage, "选择失败",
                $"无法使用所选文件夹：{ex.Message}\n\n仍可使用默认备份目录，或改选应用专属目录。");
        }
    }

    private async Task PickScheduleModeAsync(BackupRow row)
    {
        var labels = new[] { "关闭", "每天", "每周", "每月", "每年" };
        var choice = await Shell.Current.DisplayActionSheet("按日期自动备份", "取消", null, labels);
        var index = Array.IndexOf(labels, choice);
        if (index < 0) return;

        var mode = BackupSchedule.Modes[index];
        _s.ScheduleBackupMode = mode;
        row.ValueText = BackupSchedule.Display(mode);

        if (mode != "off")
        {
            var runNow = await Shell.Current.DisplayAlert("已开启定时备份",
                "应用启动或切到后台时会检查是否到期。是否立即备份一次？", "立即备份", "暂不");
            if (runNow)
            {
                var name = await _backup.BackupAsync();
                _s.LastScheduleBackupAt = DateTime.Now;
                await Toast($"备份成功：{name}");
            }
        }
    }

    private async Task PickScheduleKeepAsync(BackupRow row)
    {
        var options = new[] { "5 份", "10 份", "20 份", "30 份", "不自动清理" };
        var choice = await Shell.Current.DisplayActionSheet("定时备份保留份数", "取消", null, options);
        if (choice == null || choice == "取消") return;

        var keep = choice switch
        {
            "5 份" => 5,
            "10 份" => 10,
            "20 份" => 20,
            "30 份" => 30,
            _ => 0,
        };
        _s.ScheduleBackupKeep = keep;
        row.ValueText = keep <= 0 ? "不自动清理" : $"{keep} 份";
        await Toast("设置已保存，下次定时备份后按新数量清理");
    }

    private async Task ShareLatestBackupAsync()
    {
        var list = await _backup.ListBackupsAsync();
        if (list.Count == 0)
        {
            await _backup.BackupAsync();
            list = await _backup.ListBackupsAsync();
            if (list.Count == 0) { await Toast("没有可分享的备份"); return; }
        }
        var latest = list[0];
        await _backup.ShareAsync(latest.Path, latest.Name);
    }

    private static Task Toast(string msg) => UiFeedback.ToastAsync(msg);
}
