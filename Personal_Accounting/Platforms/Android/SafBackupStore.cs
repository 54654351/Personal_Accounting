using Android.Content;
using Android.Provider;
using Uri = Android.Net.Uri;
using IOException = System.IO.IOException;
using FileNotFoundException = System.IO.FileNotFoundException;
using Stream = System.IO.Stream;

namespace Personal_Accounting.Services;

/// <summary>
/// Android SAF（Storage Access Framework）目录写入实现。
/// 用户通过系统文件夹选择器授权后，应用获得 content:// 树 Uri 的持久读写权限，
/// 因此可以把备份放到下载、文档或用户自建目录，不受 Android 11+ 分区存储限制。
/// </summary>
internal sealed class SafBackupStore : IBackupStore
{
    private readonly string _treeUri;

    public SafBackupStore(string treeUri)
    {
        _treeUri = treeUri;
    }

    public string DisplayPath => DescribeTree(_treeUri);

    public static bool IsSafUri(string locator) =>
        locator.StartsWith("content://", StringComparison.OrdinalIgnoreCase);

    private static Context Context => Android.App.Application.Context;

    public Task<string> CommitAsync(string tempFile, string fileName)
    {
        var resolver = Context.ContentResolver!;
        var tree = Uri.Parse(_treeUri)!;
        var parentDocumentId = DocumentsContract.GetTreeDocumentId(tree);
        var parentUri = DocumentsContract.BuildDocumentUriUsingTree(tree, parentDocumentId)!;

        // 同名文件覆盖，避免连续备份在极端情况下产生重复条目。
        var existing = FindChildUri(fileName);
        var targetUri = existing ?? DocumentsContract.CreateDocument(
            resolver, parentUri, "application/octet-stream", fileName);

        if (targetUri == null) throw new IOException("系统未允许在所选文件夹中创建备份文件。");

        using var output = resolver.OpenOutputStream(targetUri, "wt");
        if (output == null) throw new IOException("无法写入所选备份文件夹。");
        using var input = System.IO.File.OpenRead(tempFile);
        var buffer = new byte[81920];
        int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            output.Write(buffer, 0, read);
        output.Flush();
        return Task.FromResult(targetUri.ToString()!);
    }

    public Task<Stream> OpenReadAsync(string locator)
    {
        var uri = Uri.Parse(locator) ?? throw new FileNotFoundException("备份文件 Uri 无效", locator);
        var input = Context.ContentResolver!.OpenInputStream(uri)
                    ?? throw new FileNotFoundException("无法读取备份文件", locator);
        return Task.FromResult(input);
    }

    public Task DeleteAsync(string locator)
    {
        var uri = Uri.Parse(locator);
        if (uri != null)
            DocumentsContract.DeleteDocument(Context.ContentResolver!, uri);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<BackupEntry>> ListAsync()
    {
        var result = new List<BackupEntry>();
        var resolver = Context.ContentResolver!;
        var tree = Uri.Parse(_treeUri);
        if (tree == null) return Task.FromResult<IReadOnlyList<BackupEntry>>(result);

        var parentDocumentId = DocumentsContract.GetTreeDocumentId(tree);
        var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(tree, parentDocumentId)!;
        var projection = new[]
        {
            DocumentsContract.Document.ColumnDocumentId,
            DocumentsContract.Document.ColumnDisplayName,
            DocumentsContract.Document.ColumnSize,
            DocumentsContract.Document.ColumnLastModified,
            DocumentsContract.Document.ColumnMimeType,
        };

        using var cursor = resolver.Query(childrenUri, projection, null, null, null);
        if (cursor == null) return Task.FromResult<IReadOnlyList<BackupEntry>>(result);

        var idIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDocumentId);
        var nameIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDisplayName);
        var sizeIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnSize);
        var modifiedIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnLastModified);
        var mimeIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnMimeType);

        while (cursor.MoveToNext())
        {
            var mime = mimeIndex >= 0 ? cursor.GetString(mimeIndex) : null;
            if (mime == DocumentsContract.Document.MimeTypeDir) continue;

            var name = nameIndex >= 0 ? cursor.GetString(nameIndex) : null;
            if (string.IsNullOrEmpty(name) || !name.StartsWith("sherry_backup_", StringComparison.OrdinalIgnoreCase)
                                           || !(name.EndsWith(".db", StringComparison.OrdinalIgnoreCase)
                                                || name.EndsWith(".db.enc", StringComparison.OrdinalIgnoreCase)))
                continue;

            var documentId = cursor.GetString(idIndex);
            var documentUri = DocumentsContract.BuildDocumentUriUsingTree(tree, documentId!)!;
            var size = sizeIndex >= 0 && !cursor.IsNull(sizeIndex) ? cursor.GetLong(sizeIndex) : 0;
            var modifiedMs = modifiedIndex >= 0 && !cursor.IsNull(modifiedIndex) ? cursor.GetLong(modifiedIndex) : 0;
            var modified = modifiedMs > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(modifiedMs).LocalDateTime
                : DateTime.MinValue;

            result.Add(new BackupEntry(name, documentUri.ToString()!, size, modified));
        }

        return Task.FromResult<IReadOnlyList<BackupEntry>>(result);
    }

    private Uri? FindChildUri(string fileName)
    {
        var resolver = Context.ContentResolver!;
        var tree = Uri.Parse(_treeUri)!;
        var parentDocumentId = DocumentsContract.GetTreeDocumentId(tree);
        var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(tree, parentDocumentId)!;
        var projection = new[]
        {
            DocumentsContract.Document.ColumnDocumentId,
            DocumentsContract.Document.ColumnDisplayName,
        };

        using var cursor = resolver.Query(childrenUri, projection, null, null, null);
        if (cursor == null) return null;
        var idIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDocumentId);
        var nameIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDisplayName);
        while (cursor.MoveToNext())
        {
            if (!string.Equals(cursor.GetString(nameIndex), fileName, StringComparison.OrdinalIgnoreCase))
                continue;
            var id = cursor.GetString(idIndex);
            return DocumentsContract.BuildDocumentUriUsingTree(tree, id!)!;
        }
        return null;
    }

    /// <summary>把 Android InputStream 包装成 .NET Stream。</summary>
    private sealed class ContentInputStream : Stream
    {
        private readonly System.IO.Stream _input;
        public ContentInputStream(System.IO.Stream input) => _input = input;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => _input.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing) _input.Close();
            base.Dispose(disposing);
        }
    }

    /// <summary>把 content://.../tree/primary%3ADocuments 之类的 Uri 转成用户可读路径。</summary>
    public static string DescribeTree(string treeUri)
    {
        try
        {
            var uri = Uri.Parse(treeUri);
            var docId = DocumentsContract.GetTreeDocumentId(uri);
            if (string.IsNullOrEmpty(docId)) return "已授权的文件夹";

            var decoded = Uri.Decode(docId) ?? docId;
            var colon = decoded.IndexOf(':');
            if (colon < 0) return decoded;
            var volume = decoded[..colon];
            var relative = decoded[(colon + 1)..];
            return volume.Equals("primary", StringComparison.OrdinalIgnoreCase)
                ? $"内部存储/{relative}".TrimEnd('/')
                : $"{volume}/{relative}".TrimEnd('/');
        }
        catch
        {
            return "已授权的文件夹";
        }
    }
}
