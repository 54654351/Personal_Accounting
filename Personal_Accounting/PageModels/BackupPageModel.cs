using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Personal_Accounting.PageModels;

public partial class BackupRow : ObservableObject
{
    [ObservableProperty] private string title = "";
    [ObservableProperty] private string? subtitle;
    public bool IsToggle { get; set; }
    public bool ShowChevron { get; set; }
    public string Key { get; set; } = "";
    /// <summary>尚未开放的条目用小灰字显示，可操作条目用大黑字</summary>
    public bool IsOperable { get; set; } = true;
    [ObservableProperty] private bool boolValue;
    [ObservableProperty] private string valueText = "";
    /// <summary>同一页面中按当前备份频率显示/隐藏日期设置行。</summary>
    [ObservableProperty] private bool isVisible = true;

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
    private BackupRow? _scheduleModeRow;
    private BackupRow? _scheduleDayRow;
    private BackupRow? _scheduleYearMonthRow;
    private BackupRow? _scheduleYearDayRow;

    private string ScheduleSummary => BackupSchedule.Summary(
        _s.ScheduleBackupMode,
        _s.ScheduleBackupWeekDay,
        _s.ScheduleBackupMonthDay,
        _s.ScheduleBackupYearMonth,
        _s.ScheduleBackupYearDay);

    private string ScheduleDateSummary => BackupSchedule.DateSummary(
        _s.ScheduleBackupMode,
        _s.ScheduleBackupWeekDay,
        _s.ScheduleBackupMonthDay,
        _s.ScheduleBackupYearMonth,
        _s.ScheduleBackupYearDay);

    public void Load()
    {
        // 从备份文件管理等子页返回时无需重建全部行，否则 CollectionView 会整表刷新并丢失滚动位置。
        if (Groups.Count > 0)
        {
            UpdateScheduleRows();
            return;
        }

        _scheduleModeRow = null;
        _scheduleDayRow = null;
        _scheduleYearMonthRow = null;
        _scheduleYearDayRow = null;

        Groups.Add(Make("云备份",
            Info("打开云备份", "尚未开放：当前仅支持本地备份与恢复", "cloud_open", "尚未开放"),
            Info("重新上传备份", "当云备份数据一直缺失或错误时，此操作可将本地数据重新同步至云端服务器", "cloud_upload", "执行"),
            Info("重下载备份", "当本地数据一直缺失或错误时，此操作可将云备份数据重新同步至本地", "cloud_download", "执行"),
            Info("多设备使用", "使用多台设备同时记账，建议开启此选项", "多设备使用", ""),
            Info("附件自动上传", "附件和图片会自动上传至云端备份", "附件自动上传", "")));

        Groups.Add(Make("云数据删除",
            Info("云数据清除", "完全清除服务器端的数据", "cloud_clear", "清除"),
            Tap("本地数据清除", "清除本地数据，但会保留备份文件", "local_clear", "清除"),
            Tap("恢复历史数据", "当你操作错误时，可恢复至历史某一时间点数据", "history_restore", "执行")));

        Groups.Add(Make("本地备份",
            Tap("数据迁移", "将一台设备的数据迁移至另一台设备", "migrate", "分享"),
            Tap("执行本地备份", "将当前数据备份到本地文件夹", "local_backup", "执行"),
            Tap("恢复本地备份", "从备份文件恢复数据", "local_restore", "选择"),
            Tap("备份文件管理", "删除你不在本地备份的数据文件", "file_manage", "管理")));

        _scheduleModeRow = Tap("按日期自动备份", "按周 / 月 / 年指定日期，启动和切后台时检查，错过后自动补备", "schedule_mode", ScheduleSummary);
        _scheduleDayRow = Tap("备份日", null, "schedule_day", ScheduleDateSummary);
        _scheduleYearMonthRow = Tap("备份月份", "每年在选定月份执行", "schedule_year_month", $"{_s.ScheduleBackupYearMonth}月");
        _scheduleYearDayRow = Tap("备份日期", "指定月份没有该日时，在该月最后一天执行", "schedule_year_day", $"{_s.ScheduleBackupYearDay}日");

        Groups.Add(Make("本地自动备份",
            Toggle("离开应用时自动备份一次", "切到后台或返回桌面时备份，最多保留最近 10 份", _s.LocalAutoBackup),
            _scheduleModeRow,
            _scheduleDayRow,
            _scheduleYearMonthRow,
            _scheduleYearDayRow,
            Tap("自动备份保留份数", "超过份数后自动删除最旧的定时备份；0 表示不清理", "schedule_keep",
                _s.ScheduleBackupKeep <= 0 ? "不自动清理" : $"{_s.ScheduleBackupKeep} 份"),
            Tap("备份文件夹", "点此选择系统文件夹；留空恢复默认目录", "backup_path", _backup.GetBackupDirectory()),
            Tap("恢复默认文件夹", null, "backup_path_reset", BackupService.GetDefaultDirectory())));

        Groups.Add(Make("WebDAV备份",
            Info("网盘备份配置", "将备份文件同步至支持WebDAV的网盘", "webdav_cfg",
                string.IsNullOrWhiteSpace(_s.WebDavConfig) ? "未配置" : "已配置"),
            Info("执行网盘备份", "将数据文件保存在配置的网盘中", "webdav_backup", "执行"),
            Info("恢复网盘备份", "从网盘恢复你的数据文件", "webdav_restore", "执行"),
            Info("备份文件管理", "删除你在网盘中的数据文件", "webdav_manage", "管理"),
            Info("网盘自动备份", "尚未开放：WebDAV 同步开发中", "网盘自动备份", ""),
            Value("每日自动备份次数", "设置每日自动备份次数，节省流量", "daily_limit")));

        UpdateScheduleRows();
    }

    /// <summary>按频率显示对应日期项，并处理最后一行的分隔线（分隔线不占高度，无需额外处理）。</summary>
    private void UpdateScheduleRows()
    {
        var mode = _s.ScheduleBackupMode;
        if (_scheduleDayRow != null)
        {
            _scheduleDayRow.IsVisible = mode is "weekly" or "monthly";
            _scheduleDayRow.Title = mode == "monthly" ? "每月备份日期" : "每周备份日";
            _scheduleDayRow.Subtitle = mode == "monthly"
                ? "选择 1~31 日；当月没有该日时在最后一天备份"
                : "选择每周执行备份的星期";
            _scheduleDayRow.ValueText = ScheduleDateSummary;
        }

        if (_scheduleYearMonthRow != null)
        {
            _scheduleYearMonthRow.IsVisible = mode == "yearly";
            _scheduleYearMonthRow.ValueText = $"{_s.ScheduleBackupYearMonth}月";
        }

        if (_scheduleYearDayRow != null)
        {
            _scheduleYearDayRow.IsVisible = mode == "yearly";
            _scheduleYearDayRow.ValueText = $"{_s.ScheduleBackupYearDay}日";
        }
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
    /// <summary>尚未开放的条目：小灰字、无开关/箭头，点击仅提示未开放</summary>
    private BackupRow Info(string title, string? sub, string key, string value = "") =>
        new() { Title = title, Subtitle = sub, IsToggle = false, ShowChevron = false, Key = key, ValueText = value, ItemTappedCommand = ItemTappedCommand, IsOperable = false };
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
                case "schedule_day":
                    await PickScheduleDayAsync();
                    break;
                case "schedule_year_month":
                    await PickScheduleYearMonthAsync();
                    break;
                case "schedule_year_day":
                    await PickScheduleYearDayAsync();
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
        var changed = mode != _s.ScheduleBackupMode;
        _s.ScheduleBackupMode = mode;
        row.ValueText = ScheduleSummary;
        UpdateScheduleRows();

        if (mode != "off" && changed)
        {
            var runNow = await Shell.Current.DisplayAlert("已开启定时备份",
                "应用启动或切到后台时会检查是否到期，错过计划日期后会自动补备。是否立即备份一次？", "立即备份", "暂不");
            if (runNow)
            {
                var name = await _backup.BackupAsync();
                _s.LastScheduleBackupAt = DateTime.Now;
                await Toast($"备份成功：{name}");
            }
            else
            {
                // 修改规则后从下一个计划日开始，避免把今天之前的日期立即判定为“已错过”。
                ResetScheduleBaseline();
            }
        }
    }

    private async Task PickScheduleDayAsync()
    {
        if (_s.ScheduleBackupMode == "weekly")
        {
            var labels = Enumerable.Range(1, 7).Select(BackupSchedule.WeekdayText).ToArray();
            var current = BackupSchedule.WeekdayText(_s.ScheduleBackupWeekDay);
            var choice = await Shell.Current.DisplayActionSheet(
                $"每周哪一天备份（当前：{current}）", "取消", null, labels);
            var index = Array.IndexOf(labels, choice);
            if (index < 0) return;

            _s.ScheduleBackupWeekDay = index + 1;
        }
        else if (_s.ScheduleBackupMode == "monthly")
        {
            var labels = Enumerable.Range(1, 31).Select(day => $"{day}日").ToArray();
            var current = Math.Clamp(_s.ScheduleBackupMonthDay, 1, 31);
            var choice = await Shell.Current.DisplayActionSheet(
                $"每月哪一天备份（当前：{current}日；无此日期的月份在月末执行）",
                "取消", null, labels);
            var index = Array.IndexOf(labels, choice);
            if (index < 0) return;

            _s.ScheduleBackupMonthDay = index + 1;
        }
        else
        {
            return;
        }

        ResetScheduleBaseline();
        RefreshScheduleSummary();
        await Toast("备份日已保存，将从下一个计划日开始执行；如需现在备份请点「执行本地备份」");
    }

    private async Task PickScheduleYearMonthAsync()
    {
        var labels = Enumerable.Range(1, 12).Select(month => $"{month}月").ToArray();
        var current = Math.Clamp(_s.ScheduleBackupYearMonth, 1, 12);
        var choice = await Shell.Current.DisplayActionSheet(
            $"每年几月备份（当前：{current}月）", "取消", null, labels);
        var index = Array.IndexOf(labels, choice);
        if (index < 0) return;

        _s.ScheduleBackupYearMonth = index + 1;
        ResetScheduleBaseline();
        RefreshScheduleSummary();
    }

    private async Task PickScheduleYearDayAsync()
    {
        var labels = Enumerable.Range(1, 31).Select(day => $"{day}日").ToArray();
        var current = Math.Clamp(_s.ScheduleBackupYearDay, 1, 31);
        var choice = await Shell.Current.DisplayActionSheet(
            $"每年{_s.ScheduleBackupYearMonth}月哪一天备份（当前：{current}日；无此日期时在月末执行）",
            "取消", null, labels);
        var index = Array.IndexOf(labels, choice);
        if (index < 0) return;

        _s.ScheduleBackupYearDay = index + 1;
        ResetScheduleBaseline();
        RefreshScheduleSummary();
    }

    private void RefreshScheduleSummary()
    {
        if (_scheduleModeRow != null) _scheduleModeRow.ValueText = ScheduleSummary;
        UpdateScheduleRows();
    }

    /// <summary>改变计划日后，以本次设置时间作为已检查基线，等待下一个计划日。</summary>
    private void ResetScheduleBaseline() => _s.LastScheduleBackupAt = DateTime.Now;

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
