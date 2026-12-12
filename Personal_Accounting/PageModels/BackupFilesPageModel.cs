using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Personal_Accounting.PageModels;

public partial class BackupFilesPageModel : ObservableObject
{
    private readonly BackupService _backup;

    public BackupFilesPageModel(BackupService backup) => _backup = backup;

    public ObservableCollection<BackupFileInfo> Items { get; } = new();

    public void Load() => _ = LoadAsync();

    public async Task LoadAsync()
    {
        Items.Clear();
        foreach (var f in await _backup.ListBackupsAsync())
        {
            f.ShareCommand = ShareCommand;
            f.DeleteCommand = DeleteCommand;
            Items.Add(f);
        }
    }

    [RelayCommand]
    public async Task RestoreAsync(BackupFileInfo? file)
    {
        if (file == null) return;
        var ok = await Shell.Current.DisplayAlert("恢复备份", $"用「{file.Name}」覆盖当前数据？建议先备份。", "恢复", "取消");
        if (!ok) return;
        try
        {
            await _backup.RestoreAsync(file.Path);
            await UiFeedback.AlertAsync(Shell.Current?.CurrentPage, "已恢复", "数据已恢复完成，建议重启应用。", "好");
        }
        catch (Exception ex)
        {
            await UiFeedback.AlertAsync(Shell.Current?.CurrentPage, "恢复失败", ex.Message, "好");
        }
    }

    [RelayCommand]
    public async Task ShareAsync(BackupFileInfo? file)
    {
        if (file == null) return;
        try { await _backup.ShareAsync(file.Path, file.Name); }
        catch (Exception ex) { await UiFeedback.AlertAsync(Shell.Current?.CurrentPage, "分享失败", ex.Message); }
    }

    [RelayCommand]
    public async Task DeleteAsync(BackupFileInfo? file)
    {
        if (file == null) return;
        var ok = await Shell.Current.DisplayAlert("删除备份", $"确定删除「{file.Name}」？", "删除", "取消");
        if (!ok) return;
        try
        {
            await _backup.DeleteBackupAsync(file.Path);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await UiFeedback.AlertAsync(Shell.Current?.CurrentPage, "删除失败", ex.Message);
        }
    }
}
