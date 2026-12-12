namespace Personal_Accounting.Services;

/// <summary>备份目录选择结果：物理路径 + 可选的 Android SAF 授权 Uri。</summary>
public sealed record BackupFolderChoice(string DisplayPath, string TreeUri);

/// <summary>打开系统文件夹选择器；Android 使用 OPEN_DOCUMENT_TREE 以获得可持久写入的授权。</summary>
public static class BackupFolderPicker
{
    public static async Task<BackupFolderChoice?> PickAsync()
    {
#if ANDROID
        var activity = Platform.CurrentActivity
                        ?? throw new InvalidOperationException("当前没有可用的 Android 页面。");

        var source = new TaskCompletionSource<Android.Net.Uri?>(TaskCreationOptions.RunContinuationsAsynchronously);
        MainActivity.BackupFolderSource = source;

        try
        {
            var intent = new Android.Content.Intent(Android.Content.Intent.ActionOpenDocumentTree);
            activity.StartActivityForResult(intent, MainActivity.BackupFolderRequestCode);
        }
        catch
        {
            MainActivity.BackupFolderSource = null;
            throw;
        }

        var uri = await source.Task;
        if (uri == null) return null;
        var tree = uri.ToString() ?? "";
        return new BackupFolderChoice(SafBackupStore.DescribeTree(tree), tree);
#else
        var result = await CommunityToolkit.Maui.Storage.FolderPicker.Default.PickAsync(
            "选择备份文件夹", CancellationToken.None);
        if (!result.IsSuccessful || result.Folder == null)
        {
            if (result.Exception is OperationCanceledException) return null;
            if (result.Exception != null) throw result.Exception;
            return null;
        }
        return new BackupFolderChoice(result.Folder.Path, "");
#endif
    }
}
