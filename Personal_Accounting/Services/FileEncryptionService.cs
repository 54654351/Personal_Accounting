using System.Text;
using Microsoft.Maui.Storage;

namespace Personal_Accounting.Services;

/// <summary>
/// 导出文件与本地备份的口令加密（加密算法见 <see cref="EncryptionCore"/>）。
/// 负责口令的保存（SecureStorage，失败回退 Preferences）与文件读写。
/// 说明：加密后文件为应用自有容器（扩展名追加 .enc），需要在应用内导入 / 恢复时解密。
/// </summary>
public static class FileEncryptionService
{
    /// <summary>加密文件后缀，导出与备份统一追加。</summary>
    public const string Suffix = ".enc";

    /// <summary>加密文件头长度，用于快速探测。</summary>
    private const int HeaderLength = 8;

    private const string SecureKey = "file_encrypt_pwd";
    private const string FallbackKey = "file_encrypt_pwd_b64";

    private static string? _password;
    private static bool _loaded;

    /// <summary>读取已保存的加密口令；未设置返回 null。结果会缓存，避免重复访问安全存储。</summary>
    public static async Task<string?> GetPasswordAsync()
    {
        if (_loaded) return _password;
        _loaded = true;

        try
        {
            _password = await SecureStorage.Default.GetAsync(SecureKey);
            if (!string.IsNullOrEmpty(_password)) return _password;
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("读取安全存储中的文件加密密码失败，回退本地偏好。", ex);
        }

        try
        {
            var encoded = Preferences.Default.Get(FallbackKey, "");
            if (!string.IsNullOrEmpty(encoded))
                _password = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("读取本地偏好中的文件加密密码失败。", ex);
        }

        return _password;
    }

    public static async Task<bool> HasPasswordAsync() => !string.IsNullOrEmpty(await GetPasswordAsync());

    /// <summary>保存口令：优先系统安全存储，不可用时退回本地偏好（Base64）。</summary>
    public static async Task SetPasswordAsync(string password)
    {
        _password = password;
        _loaded = true;

        var secured = false;
        try
        {
            await SecureStorage.Default.SetAsync(SecureKey, password);
            secured = true;
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("写入安全存储失败，改为本地偏好保存加密密码。", ex);
        }

        try
        {
            if (secured) Preferences.Default.Remove(FallbackKey);
            else Preferences.Default.Set(FallbackKey, Convert.ToBase64String(Encoding.UTF8.GetBytes(password)));
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("写入本地偏好保存加密密码失败。", ex);
        }
    }

    public static Task ClearPasswordAsync()
    {
        _password = null;
        _loaded = true;

        try
        {
            SecureStorage.Default.Remove(SecureKey);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("清除安全存储中的加密密码失败。", ex);
        }

        Preferences.Default.Remove(FallbackKey);
        return Task.CompletedTask;
    }

    /// <summary>按文件头判断字节流是否为加密文件。</summary>
    public static bool IsEncrypted(byte[] data) => EncryptionCore.IsEncrypted(data);

    public static bool IsEncryptedFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return path.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase);
            using var stream = File.OpenRead(path);
            var head = new byte[HeaderLength];
            var read = stream.Read(head, 0, head.Length);
            return read == head.Length && EncryptionCore.IsEncrypted(head);
        }
        catch
        {
            return path.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>加密字节流；口令为空时原样返回。</summary>
    public static byte[] Encrypt(byte[] plain, string? password) =>
        string.IsNullOrEmpty(password) ? plain : EncryptionCore.Encrypt(plain, password!);

    /// <summary>解密字节流；失败（口令不对或文件损坏）返回 null。</summary>
    public static byte[]? TryDecrypt(byte[] data, string? password)
    {
        var plain = EncryptionCore.TryDecrypt(data, password ?? "");
        if (plain == null && IsEncrypted(data))
            AppDiagnostics.Log("解密文件失败：密码错误或文件已损坏。");
        return plain;
    }

    /// <summary>解密文件到缓存临时文件；密码错误或文件损坏返回 null。</summary>
    public static string? TryDecryptFile(string path, string password)
    {
        try
        {
            var data = File.ReadAllBytes(path);
            var plain = TryDecrypt(data, password);
            if (plain == null) return null;

            var dir = Path.Combine(FileSystem.CacheDirectory, "decrypt");
            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, $"dec_{Guid.NewGuid():N}.db");
            File.WriteAllBytes(target, plain);
            return target;
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("解密备份文件失败。", ex);
            return null;
        }
    }

    /// <summary>加密文件；写入失败时删除半成品。</summary>
    public static async Task EncryptFileAsync(string sourcePath, string destPath, string password)
    {
        var plain = await File.ReadAllBytesAsync(sourcePath);
        var encrypted = Encrypt(plain, password);
        try
        {
            await File.WriteAllBytesAsync(destPath, encrypted);
        }
        catch
        {
            if (File.Exists(destPath)) File.Delete(destPath);
            throw;
        }
    }

    /// <summary>导出 / 备份文件名补上 .enc 后缀（已存在则不重复追加）。</summary>
    public static string WithSuffix(string fileName) =>
        fileName.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase) ? fileName : fileName + Suffix;

    /// <summary>去掉 .enc 后缀，用于让导入逻辑按真实扩展名解析。</summary>
    public static string WithoutSuffix(string fileName) =>
        fileName.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)
            ? fileName[..^Suffix.Length]
            : fileName;
}
