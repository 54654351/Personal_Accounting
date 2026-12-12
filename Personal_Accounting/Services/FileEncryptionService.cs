using System.Security.Cryptography;
using System.Text;
using Microsoft.Maui.Storage;

namespace Personal_Accounting.Services;

/// <summary>
/// 导出文件与本地备份的口令加密。
/// 采用 AES-256-CBC + HMAC-SHA256（先加密后校验），密钥由 PBKDF2-SHA256 从口令派生；
/// 文件头写入固定标识，导入 / 恢复时可自动识别是否为加密文件。
/// 说明：加密后文件为自定义容器（扩展名追加 .enc），需要在应用内导入 / 恢复时解密。
/// </summary>
public static class FileEncryptionService
{
    /// <summary>加密文件后缀，导出与备份统一追加。</summary>
    public const string Suffix = ".enc";

    private const string SecureKey = "file_encrypt_pwd";
    private const string FallbackKey = "file_encrypt_pwd_b64";
    private const int SaltSize = 16;
    private const int IvSize = 16;
    private const int MacSize = 32;
    private const int Iterations = 100_000;

    private static readonly byte[] Magic = "PAENC001"u8.ToArray();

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
    public static bool IsEncrypted(byte[] data) =>
        data.Length >= Magic.Length && data.AsSpan(0, Magic.Length).SequenceEqual(Magic);

    public static bool IsEncryptedFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return path.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase);
            using var stream = File.OpenRead(path);
            var head = new byte[Magic.Length];
            var read = stream.Read(head, 0, head.Length);
            return read == head.Length && head.AsSpan().SequenceEqual(Magic);
        }
        catch
        {
            return path.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>加密字节流；口令为空时原样返回。</summary>
    public static byte[] Encrypt(byte[] plain, string? password)
    {
        if (string.IsNullOrEmpty(password)) return plain;

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var iv = RandomNumberGenerator.GetBytes(IvSize);
        var (encKey, macKey) = DeriveKeys(password!, salt);

        byte[] cipher;
        using (var aes = Aes.Create())
        {
            aes.Key = encKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var encryptor = aes.CreateEncryptor();
            cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
        }

        var body = new byte[Magic.Length + SaltSize + IvSize + cipher.Length];
        Buffer.BlockCopy(Magic, 0, body, 0, Magic.Length);
        Buffer.BlockCopy(salt, 0, body, Magic.Length, SaltSize);
        Buffer.BlockCopy(iv, 0, body, Magic.Length + SaltSize, IvSize);
        Buffer.BlockCopy(cipher, 0, body, Magic.Length + SaltSize + IvSize, cipher.Length);

        var mac = HMACSHA256.HashData(macKey, body);
        var output = new byte[body.Length + MacSize];
        Buffer.BlockCopy(body, 0, output, 0, body.Length);
        Buffer.BlockCopy(mac, 0, output, body.Length, MacSize);
        return output;
    }

    /// <summary>解密字节流；失败（口令不对或文件损坏）返回 null。</summary>
    public static byte[]? TryDecrypt(byte[] data, string? password)
    {
        if (string.IsNullOrEmpty(password) || !IsEncrypted(data)) return null;

        try
        {
            var bodyLength = data.Length - MacSize;
            if (bodyLength <= Magic.Length + SaltSize + IvSize) return null;

            var salt = data.AsSpan(Magic.Length, SaltSize).ToArray();
            var iv = data.AsSpan(Magic.Length + SaltSize, IvSize).ToArray();
            var (encKey, macKey) = DeriveKeys(password!, salt);

            var expected = HMACSHA256.HashData(macKey, data.AsSpan(0, bodyLength).ToArray());
            if (!CryptographicOperations.FixedTimeEquals(expected, data.AsSpan(bodyLength, MacSize)))
                return null;

            var cipherLength = bodyLength - Magic.Length - SaltSize - IvSize;
            using var aes = Aes.Create();
            aes.Key = encKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var decryptor = aes.CreateDecryptor();
            return decryptor.TransformFinalBlock(data, bodyLength - cipherLength, cipherLength);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log("解密文件失败。", ex);
            return null;
        }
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

    private static (byte[] EncKey, byte[] MacKey) DeriveKeys(string password, byte[] salt)
    {
        var material = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 64);
        return (material[..32], material[32..]);
    }
}
